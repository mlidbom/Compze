using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Typermedia;
using System.Globalization;
using Compze.Tessaging._internal.Transport;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Compze.Tessaging._internal.Transport.AspNetCore;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging.Transport.AspNetCore._private;

#pragma warning disable CA1031 //We catch all exceptions here to route them back to the client, exactly as the named-pipe transport server does.

///<summary>The ASP.NET Core dispatch surface of the endpoint's transport server: receives every communication style's requests<br/>
/// on their per-kind routes (<see cref="HttpConstants.Routes"/>), rebuilds each <see cref="TransportRequest"/> from route, headers<br/>
/// and body, and dispatches it through the endpoint's one <see cref="TransportRequestHandlerMap"/>. A handler exception travels<br/>
/// back as a problem response the client rethrows as <see cref="TessageHandlerFailedException"/> — the web-stack counterpart<br/>
/// of the named-pipe transport server's request serving.</summary>
[Route(HttpConstants.VersionedRoute)]
class TransportRequestController : Controller
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Scoped.For<TransportRequestController>()
                               .CreatedBy((TransportRequestHandlerMap handlers) => new TransportRequestController(handlers)));

   readonly TransportRequestHandlerMap _handlers;

   TransportRequestController(TransportRequestHandlerMap handlers) => _handlers = handlers;

   [HttpPost(HttpConstants.Routes.Tessaging.Tevent)]
   public Task ExactlyOnceTeventAsync() => DispatchAsync(TransportRequestKind.ExactlyOnceTevent);

   [HttpPost(HttpConstants.Routes.Tessaging.Tommand)]
   public Task ExactlyOnceTommandAsync() => DispatchAsync(TransportRequestKind.ExactlyOnceTommand);

   [HttpPost(HttpConstants.Routes.Tessaging.BestEffortTevent)]
   public Task BestEffortTeventAsync() => DispatchAsync(TransportRequestKind.BestEffortTevent);

   [HttpPost(HttpConstants.Routes.Typermedia.Tuery)]
   public Task TypermediaTueryAsync() => DispatchAsync(TransportRequestKind.TypermediaTuery);

   [HttpPost(HttpConstants.Routes.Typermedia.TommandWithResult)]
   public Task TypermediaTommandWithResultAsync() => DispatchAsync(TransportRequestKind.TypermediaTommandWithResult);

   [HttpPost(HttpConstants.Routes.Typermedia.TommandNoResult)]
   public Task TypermediaVoidTommandAsync() => DispatchAsync(TransportRequestKind.TypermediaVoidTommand);

   [HttpPost(HttpConstants.Routes.EndpointInformation.Query)]
   public Task EndpointDiscoveryQueryAsync() => DispatchAsync(TransportRequestKind.EndpointDiscoveryQuery);

   [HttpPost("~/" + HttpConstants.Routes.Tessaging.Tevent)]
   [HttpPost("~/" + HttpConstants.Routes.Tessaging.Tommand)]
   [HttpPost("~/" + HttpConstants.Routes.Tessaging.BestEffortTevent)]
   [HttpPost("~/" + HttpConstants.Routes.Typermedia.Tuery)]
   [HttpPost("~/" + HttpConstants.Routes.Typermedia.TommandWithResult)]
   [HttpPost("~/" + HttpConstants.Routes.Typermedia.TommandNoResult)]
   [HttpPost("~/" + HttpConstants.Routes.EndpointInformation.Query)]
   public IActionResult RouteOfTheFirstVersion() => RefusalThatNamesThisVersion();

   ///<summary>Answers a request on a route of any version but this one, earlier or later, with a refusal that names this<br/>
   /// version. The routes of this version are matched before this one: they are spelled out.</summary>
   [HttpPost("~/" + HttpConstants.WhatTheRoutesOfEveryVersionBeginWith + "{version:int}/{**route}")]
   public IActionResult RouteOfAnotherVersion(int version) => version == HttpConstants.ProtocolVersionNumber ? NotFound() : RefusalThatNamesThisVersion();

   ///<summary>What a client of another version of the protocol is answered, before anything is dispatched: HTTP 426, Upgrade<br/>
   /// Required, with this endpoint's version in the header <see cref="HttpConstants.Headers.Protocol"/>, which is how the<br/>
   /// client can tell its caller which version each of the two speaks.</summary>
   IActionResult RefusalThatNamesThisVersion()
   {
      Response.Headers[HttpConstants.Headers.Protocol] = HttpConstants.ProtocolVersion;
      return Problem(statusCode: StatusCodes.Status426UpgradeRequired, type: "UnsupportedProtocol", detail: $"This endpoint speaks Compze transport version {HttpConstants.ProtocolVersion}.");
   }

   async Task DispatchAsync(TransportRequestKind kind)
   {
      using var stop = _handlers.ForcedStop.Register(HttpContext.Abort);
      var request = await ReadRequestAsync(kind).caf();
      var abandoned = HttpContext.RequestAborted;
      await RunOutsideRequestContextAsync(() => _handlers.DispatchRemoteAsync(request, WriteResponseAsync, abandoned)).caf();
   }

   async Task WriteResponseAsync(TransportResponse response)
   {
      var (outcome, bytes) = response.Encode(EncodeResponse);
      Response.StatusCode = HttpConstants.StatusCode(outcome);
      Response.Headers[HttpConstants.Headers.Protocol] = HttpConstants.ProtocolVersion;
      Response.Headers[HttpConstants.Headers.Outcome] = ((byte)outcome).ToString(CultureInfo.InvariantCulture);
      Response.ContentLength = bytes.Length;
      if(bytes.Length != 0)
      {
         Response.ContentType = outcome == TransportOutcome.Success ? "text/plain; charset=utf-8" : "application/problem+json";
         await Response.Body.WriteAsync(bytes, HttpContext.RequestAborted).caf();
      }
      await Response.CompleteAsync().caf();
   }

   static (TransportOutcome Outcome, byte[] Bytes) EncodeResponse(TransportResponse response)
   {
      if(response.Outcome == TransportOutcome.Success) return (response.Outcome, TransportText.Utf8.GetBytes(response.Payload));
      if(response.Outcome is TransportOutcome.StoppingBeforeExecution or TransportOutcome.ExpiredBeforeExecution) return (response.Outcome, []);
      //JSON escaping could replace invalid diagnostic text. Apply the same strict encoding policy on both transports.
      TransportText.Utf8.GetByteCount(response.FailureType);
      TransportText.Utf8.GetByteCount(response.Detail);
      var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails { Status = HttpConstants.StatusCode(response.Outcome), Type = response.FailureType, Detail = response.Detail };
      return (response.Outcome, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(problem, System.Text.Json.JsonSerializerOptions.Web));
   }

   async Task<TransportRequest> ReadRequestAsync(TransportRequestKind kind)
   {
      //Read before the body: the time remaining counts from when the call arrives.
      RemoteCallDeadline? deadline = TransportRequest.IsTypermedia(kind)
                                        ? RemoteCallDeadline.OfACallArrivingWith(long.Parse(Request.Headers[HttpConstants.Headers.DeadlineMillisecondsRemaining].Single()!, CultureInfo.InvariantCulture))
                                        : null;
      var tessageId = new TessageId(Guid.Parse(Request.Headers[HttpConstants.Headers.TessageId][0]._assert().NotNull()));
      var payloadTypeIdString = Request.Headers[HttpConstants.Headers.PayLoadTypeId][0]._assert().NotNull();
      var payloadTypeName = Uri.UnescapeDataString(Request.Headers[HttpConstants.Headers.PayloadTypeName][0]._assert().NotNull());

      using var reader = new StreamReader(HttpContext.Request.Body);
      var body = await reader.ReadToEndAsync(HttpContext.RequestAborted).caf();
      if(body.Length == 0) throw new InvalidDataException("A transport request requires a complete nonempty body.");
      return new TransportRequest(kind, tessageId, payloadTypeIdString, payloadTypeName, body, ReadDeliveryStreamPosition(kind), deadline);
   }

   ///<summary>The exactly-once kinds always carry the tessage's <see cref="DeliveryStreamPosition"/> in the<br/>
   /// <see cref="HttpConstants.Headers"/>, so its presence is decided by the request's kind, mirroring the client's writing.</summary>
   DeliveryStreamPosition? ReadDeliveryStreamPosition(TransportRequestKind kind)
   {
      if(kind is not (TransportRequestKind.ExactlyOnceTevent or TransportRequestKind.ExactlyOnceTommand)) return null;
      var senderEndpointId = new EndpointId(Guid.Parse(Request.Headers[HttpConstants.Headers.SenderEndpointId][0]._assert().NotNull()));
      var sequenceNumber = long.Parse(Request.Headers[HttpConstants.Headers.DeliveryStreamSequenceNumber][0]._assert().NotNull(), System.Globalization.CultureInfo.InvariantCulture);
      var predecessorSequenceNumber = long.Parse(Request.Headers[HttpConstants.Headers.DeliveryStreamPredecessorSequenceNumber][0]._assert().NotNull(), System.Globalization.CultureInfo.InvariantCulture);
      return new DeliveryStreamPosition(senderEndpointId, sequenceNumber, predecessorSequenceNumber);
   }

   ///<summary>Handlers run outside the MVC request's execution context, so no ambient request state flows into them — the same<br/>
   /// clean environment the named-pipe transport server gives the very same handlers.</summary>
   static Task RunOutsideRequestContextAsync(Func<Task> handleRequest)
   {
      using(ExecutionContext.SuppressFlow())
         return Task.Run(handleRequest);
   }
}
