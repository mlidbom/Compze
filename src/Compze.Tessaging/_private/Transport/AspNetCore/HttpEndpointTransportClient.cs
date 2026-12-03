using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._internal.Transport.AspNetCore;
using System.Globalization;
using Compze.Tessaging.Typermedia;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Transport.AspNetCore;

///<summary>The HTTP implementation of <see cref="IEndpointTransportClient"/>: posts each request to its kind's route<br/>
/// (<see cref="HttpConstants.Routes"/>) on the endpoint's ASP.NET Core transport server, carrying the envelope identity in the<br/>
/// <see cref="HttpConstants.Headers"/> and the serialized tessage as the request body.</summary>
class HttpEndpointTransportClient : IEndpointTransportClient
{
   readonly IHttpClientFactoryCE _httpClientFactory;

   internal HttpEndpointTransportClient(IHttpClientFactoryCE httpClientFactory) => _httpClientFactory = httpClientFactory;

   public async Task<string> SendAsync(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default)
   {
      var requestUri = new Uri(address.Uri, $"{HttpConstants.VersionedRoute}/{RouteFor(request.Kind)}");

      using var httpClient = _httpClientFactory.CreateClient();
      if(request.Deadline.HasValue) httpClient.Timeout = Timeout.InfiniteTimeSpan;
      using var content = new RequestContent(request);
      content.Headers.Add(HttpConstants.Headers.TessageId, request.TessageId.ToString());
      content.Headers.Add(HttpConstants.Headers.PayLoadTypeId, request.PayloadTypeIdString);
      content.Headers.Add(HttpConstants.Headers.PayloadTypeName, Uri.EscapeDataString(request.PayloadTypeName));
      if(request.Deadline is {} deadline)
         content.Headers.Add(HttpConstants.Headers.DeadlineMillisecondsRemaining, deadline.MillisecondsRemaining.ToString(CultureInfo.InvariantCulture));
      if(request.DeliveryStreamPosition is { } position)
      {
         content.Headers.Add(HttpConstants.Headers.SenderEndpointId, position.SenderEndpointId.Value.ToString());
         content.Headers.Add(HttpConstants.Headers.DeliveryStreamSequenceNumber, position.SequenceNumber.ToString(System.Globalization.CultureInfo.InvariantCulture));
         content.Headers.Add(HttpConstants.Headers.DeliveryStreamPredecessorSequenceNumber, position.PredecessorSequenceNumber.ToString(System.Globalization.CultureInfo.InvariantCulture));
      }

      cancellationToken.ThrowIfCancellationRequested();
      try
      {
         using var response = await httpClient.PostAsync(requestUri, content, cancellationToken).caf();
         var answer = await ReadResponseAsync(response, cancellationToken).caf();
         return answer.ResultFor(request, requestUri.ToString());
      }
      catch(EndpointSpeaksAnotherProtocolVersionException failure) //The endpoint refused the request before dispatching it, so nothing was executed.
      {
         throw PeerExchangeFailedException.BeforeSending($"The endpoint at {address} refused the request before dispatching it: {failure.Message}", failure);
      }
      // HttpConnectionPool reads Socket.RemoteEndPoint after connecting. A peer lost there can escape PostAsync as a raw NotConnected.
      catch(Exception failure) when(failure is HttpRequestException or SocketException { SocketErrorCode: SocketError.NotConnected })
      {
         throw content.BodyOffered
                  ? PeerExchangeFailedException.Unanswered(address, failure)
                  : PeerExchangeFailedException.BeforeSending($"Could not send the request to {address}.", failure);
      }
      catch(Exception failure) when(failure is IOException or InvalidDataException or JsonException)
      {
         throw PeerExchangeFailedException.Unanswered(address, failure);
      }
      catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
      {
         throw new RemoteCallCanceledException(content.BodyOffered, cancellationToken);
      }
      catch(OperationCanceledException failure) //A time limit of the HTTP stack's own: its connect timeout or HttpClient.Timeout.
      {
         throw content.BodyOffered
                  ? PeerExchangeFailedException.Unanswered(address, new TimeoutException("The HTTP exchange timed out.", failure))
                  : PeerExchangeFailedException.BeforeSending($"Could not send the request to {address} in time.", failure);
      }
   }

   static async Task<TransportResponse> ReadResponseAsync(HttpResponseMessage response, CancellationToken token)
   {
      if(VersionOfAnEndpointThatRefusedTheRequestsVersion(response) is {} endpointsVersion)
         throw new EndpointSpeaksAnotherProtocolVersionException(thisProcessSpeaks: HttpConstants.ProtocolVersionNumber, theEndpointSpeaks: endpointsVersion);

      if(!response.Headers.TryGetValues(HttpConstants.Headers.Protocol, out var versions) || !versions.SequenceEqual([HttpConstants.ProtocolVersion]) ||
         !response.Headers.TryGetValues(HttpConstants.Headers.Outcome, out var outcomes))
         throw new InvalidDataException($"HTTP {(int)response.StatusCode} without a Compze version {HttpConstants.ProtocolVersion} outcome.");

      var codes = outcomes.ToArray();
      if(codes.Length != 1 || !byte.TryParse(codes[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code) ||
         !Enum.IsDefined((TransportOutcome)code) || (int)response.StatusCode != HttpConstants.StatusCode((TransportOutcome)code))
         throw new InvalidDataException("Invalid Compze HTTP response status or outcome.");

      var outcome = (TransportOutcome)code;
      var body = await response.Content.ReadAsStringAsync(token).caf();
      if(outcome == TransportOutcome.Success) return TransportResponse.Success(body);
      if(outcome is TransportOutcome.StoppingBeforeExecution or TransportOutcome.ExpiredBeforeExecution)
      {
         if(body.Length != 0) throw new InvalidDataException("Unexpected body for a pre-execution refusal.");
         return outcome == TransportOutcome.StoppingBeforeExecution ? TransportResponse.Stopping : TransportResponse.Expired;
      }
      var problem = JsonSerializer.Deserialize<ProblemDetails>(body, JsonSerializerOptions.Web);
      if(problem is null || string.IsNullOrEmpty(problem.Type) || string.IsNullOrEmpty(problem.Detail))
         throw new InvalidDataException("Incomplete Compze problem details.");
      return TransportResponse.Failure(outcome, problem.Type, problem.Detail);
   }

   ///<summary>The version of the protocol that the endpoint speaks, when its response is its refusal of a request for being<br/>
   /// of another version. Null for any other response.</summary>
   ///<remarks>What every version of the protocol has to keep, so that a client of another version can tell: an endpoint<br/>
   /// answers a request on a route of a version it does not speak with HTTP 426, Upgrade Required, and its own version in<br/>
   /// the header <see cref="HttpConstants.Headers.Protocol"/>, before it dispatches anything.</remarks>
   static int? VersionOfAnEndpointThatRefusedTheRequestsVersion(HttpResponseMessage response)
   {
      if(response.StatusCode != HttpStatusCode.UpgradeRequired || !response.Headers.TryGetValues(HttpConstants.Headers.Protocol, out var versions)) return null;
      return versions.ToArray() is [var version] && version != HttpConstants.ProtocolVersion && int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out var endpointsVersion)
                ? endpointsVersion
                : null;
   }

   ///<summary>The receiver requires a complete nonempty request body. Until the HTTP stack first asks to write it,<br/>
   /// a connect failure or local cancellation is provably before execution, even on a reused connection.</summary>
   sealed class RequestContent : HttpContent
   {
      readonly byte[] _body;
      internal volatile bool BodyOffered;

      internal RequestContent(TransportRequest request)
      {
         ArgumentException.ThrowIfNullOrEmpty(request.Body);
         try { _body = TransportText.Utf8.GetBytes(request.Body); }
         catch(EncoderFallbackException cause)
         {
            throw PeerExchangeFailedException.BeforeSending($"Could not encode {request.Kind} {request.TessageId} ({request.PayloadTypeIdString}) as an HTTP request.", cause);
         }
      }

      protected override bool TryComputeLength(out long length)
      {
         length = _body.Length;
         return true;
      }

      protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
         SerializeToStreamAsync(stream, context, CancellationToken.None);

      protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
      {
         BodyOffered = true;
         return stream.WriteAsync(_body, cancellationToken).AsTask();
      }
   }

   static string RouteFor(TransportRequestKind kind) =>
      kind switch
      {
         TransportRequestKind.ExactlyOnceTevent => HttpConstants.Routes.Tessaging.Tevent,
         TransportRequestKind.ExactlyOnceTommand => HttpConstants.Routes.Tessaging.Tommand,
         TransportRequestKind.BestEffortTevent => HttpConstants.Routes.Tessaging.BestEffortTevent,
         TransportRequestKind.TypermediaTuery => HttpConstants.Routes.Typermedia.Tuery,
         TransportRequestKind.TypermediaTommandWithResult => HttpConstants.Routes.Typermedia.TommandWithResult,
         TransportRequestKind.TypermediaVoidTommand => HttpConstants.Routes.Typermedia.TommandNoResult,
         TransportRequestKind.EndpointDiscoveryQuery => HttpConstants.Routes.EndpointInformation.Query,
         _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, message: null)
      };
}
