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
      var requestUri = RequestUriFor(request, address);
      using var httpClient = _httpClientFactory.CreateClient();
      if(request.Deadline.HasValue) httpClient.Timeout = Timeout.InfiniteTimeSpan;
      using var content = new RequestContent(request);
      cancellationToken.ThrowIfCancellationRequested();
      try
      {
         using var response = await httpClient.PostAsync(requestUri, content, cancellationToken).caf();
         var outcome = OutcomeOf(response);
         var answer = ResponseWith(outcome, await response.Content.ReadAsStringAsync(cancellationToken).caf());
         return answer.ResultFor(request, requestUri.ToString());
      }
      catch(Exception failure) when(IsTheExchangeFailing(failure))
      {
         throw WhatTheCallerIsToldOf(failure, content, address, cancellationToken);
      }
   }

   ///<summary>Sends as <see cref="SendAsync"/> does, with <see cref="HttpClient.Send(HttpRequestMessage, CancellationToken)"/>, which over<br/>
   /// HTTP/1.1 reads and writes with blocking calls on the calling thread. Its client's handler serves synchronous sends<br/>
   /// only (<see cref="IHttpClientFactoryCE.CreateClientForSynchronousSends"/>), so no asynchronous call ever touches a<br/>
   /// connection a synchronous send uses.</summary>
   public string Send(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default)
   {
      //todo: a synchronous send that needs a new connection still waits for a thread-pool thread, while one on an open connection
      //   needs none: .NET 11's HttpConnectionPool opens every HTTP/1.1 connection on the pool, a synchronous send's too
      //   (HttpConnectionPool.InjectNewHttp11ConnectionAsync), and HttpClient offers no way to open one on the calling thread.
      //   Accepted for HTTP by compze-owner-rep (2026-12-03, topic 274330df508746019883f3673acaf4b2): covering it would take a
      //   synchronous HTTP/1.1 exchange of Tessaging's own. See dev_docs/WIP/synchronous-remote-calls-without-the-thread-pool.md.
      var requestUri = RequestUriFor(request, address);
      using var httpClient = _httpClientFactory.CreateClientForSynchronousSends();
      if(request.Deadline.HasValue) httpClient.Timeout = Timeout.InfiniteTimeSpan;
      using var content = new RequestContent(request);
      cancellationToken.ThrowIfCancellationRequested();
      try
      {
         using var post = new HttpRequestMessage(HttpMethod.Post, requestUri) { Content = content };
         using var response = httpClient.Send(post, cancellationToken);
         var outcome = OutcomeOf(response);
         using var body = new StreamReader(response.Content.ReadAsStream(cancellationToken), TransportText.Utf8);
         return ResponseWith(outcome, body.ReadToEnd()).ResultFor(request, requestUri.ToString());
      }
      catch(Exception failure) when(IsTheExchangeFailing(failure))
      {
         throw WhatTheCallerIsToldOf(failure, content, address, cancellationToken);
      }
   }

   static Uri RequestUriFor(TransportRequest request, EndpointAddress address) => new(address.Uri, $"{HttpConstants.VersionedRoute}/{RouteFor(request.Kind)}");

   ///<summary>Whether <paramref name="failure"/>, thrown while sending a request or reading its response, is the exchange<br/>
   /// failing, which the caller is told of as <see cref="WhatTheCallerIsToldOf"/> says.</summary>
   static bool IsTheExchangeFailing(Exception failure) =>
      failure is EndpointSpeaksAnotherProtocolVersionException or HttpRequestException or SocketException { SocketErrorCode: SocketError.NotConnected } or IOException or InvalidDataException or JsonException or OperationCanceledException;

   static Exception WhatTheCallerIsToldOf(Exception failure, RequestContent content, EndpointAddress address, CancellationToken cancellationToken) => failure switch
   {
      //The endpoint refused the request before dispatching it, so nothing was executed.
      EndpointSpeaksAnotherProtocolVersionException => PeerExchangeFailedException.BeforeSending($"The endpoint at {address} refused the request before dispatching it: {failure.Message}", failure),
      //HttpConnectionPool reads Socket.RemoteEndPoint after connecting. A peer lost there can escape the send as a raw NotConnected.
      HttpRequestException or SocketException => content.BodyOffered
                                                    ? PeerExchangeFailedException.Unanswered(address, failure)
                                                    : PeerExchangeFailedException.BeforeSending($"Could not send the request to {address}.", failure),
      IOException or InvalidDataException or JsonException => PeerExchangeFailedException.Unanswered(address, failure),
      OperationCanceledException when cancellationToken.IsCancellationRequested => new RemoteCallCanceledException(content.BodyOffered, cancellationToken),
      //A time limit of the HTTP stack's own: its connect timeout or HttpClient.Timeout.
      _ => content.BodyOffered
              ? PeerExchangeFailedException.Unanswered(address, new TimeoutException("The HTTP exchange timed out.", failure))
              : PeerExchangeFailedException.BeforeSending($"Could not send the request to {address} in time.", failure)
   };

   ///<summary>The outcome a response's status and headers report, validated before its body is read.</summary>
   static TransportOutcome OutcomeOf(HttpResponseMessage response)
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

      return (TransportOutcome)code;
   }

   static TransportResponse ResponseWith(TransportOutcome outcome, string body)
   {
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
         Headers.Add(HttpConstants.Headers.TessageId, request.TessageId.ToString());
         Headers.Add(HttpConstants.Headers.PayLoadTypeId, request.PayloadTypeIdString);
         Headers.Add(HttpConstants.Headers.PayloadTypeName, Uri.EscapeDataString(request.PayloadTypeName));
         if(request.Deadline is {} deadline)
            Headers.Add(HttpConstants.Headers.DeadlineMillisecondsRemaining, deadline.MillisecondsRemaining.ToString(CultureInfo.InvariantCulture));
         if(request.DeliveryStreamPosition is {} position)
         {
            Headers.Add(HttpConstants.Headers.SenderEndpointId, position.SenderEndpointId.Value.ToString());
            Headers.Add(HttpConstants.Headers.DeliveryStreamSequenceNumber, position.SequenceNumber.ToString(CultureInfo.InvariantCulture));
            Headers.Add(HttpConstants.Headers.DeliveryStreamPredecessorSequenceNumber, position.PredecessorSequenceNumber.ToString(CultureInfo.InvariantCulture));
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

      ///<summary>How <see cref="HttpClient.Send(HttpRequestMessage, CancellationToken)"/> writes the body: synchronously.</summary>
      protected override void SerializeToStream(Stream stream, TransportContext? context, CancellationToken cancellationToken)
      {
         BodyOffered = true;
         stream.Write(_body);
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
