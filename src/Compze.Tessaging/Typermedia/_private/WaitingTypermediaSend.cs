using Compze.Internals.Logging;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Sends one tuery or typermedia tommand to the endpoint that handles it, and waits, within the handler-availability timeout of the<br/>
/// endpoint that sends it, whenever no process of that endpoint can take it: before the endpoint is connected, and each time that its process<br/>
/// rejects the call because it is stopping or can't be reached any more. The call certainly wasn't executed then, so it is sent again to the<br/>
/// endpoint's next process.</summary>
///<remarks>A call whose connection is lost before the reply arrives may have been executed. A tuery is then asked once more<br/>
/// (<see cref="SendTueryAsync"/>), and a tommand never is (<see cref="SendTommandAsync"/>).</remarks>
sealed class WaitingTypermediaSend
{
   readonly Type _tessageType;
   readonly ITypermediaRouteWait _routeWait;
   readonly RemoteCallLifetime _call;

   internal WaitingTypermediaSend(Type tessageType, ITypermediaRouteWait routeWait, RemoteCallLifetime call)
   {
      _tessageType = tessageType;
      _routeWait = routeWait;
      _call = call;
   }

   ///<summary>Sends a tommand with <paramref name="send"/>, which is passed the address of the endpoint's process. Once the tommand may have been<br/>
   /// executed, it is not sent again: sending it again could do its work twice.</summary>
   internal Task<TResult> SendTommandAsync<TResult>(Func<EndpointAddress, Task<TResult>> send) => SendUntilTakenAsync(send);

   ///<summary>The synchronous form of <see cref="SendTommandAsync"/>, for a synchronous call: it waits on the calling thread.</summary>
   internal TResult SendTommand<TResult>(Func<EndpointAddress, TResult> send) => SendUntilTaken(send);

   ///<summary>Sends a tuery with <paramref name="send"/>, which is passed the address of the endpoint's process, and once more if the connection is lost<br/>
   /// before the reply arrives. The endpoint may then have executed the tuery, or may still be executing it, but a tuery only reads, so<br/>
   /// executing it twice changes nothing.</summary>
   ///<remarks>It is asked again at once: only that shows whether the endpoint's process is still there. If it isn't, the tuery waits for the<br/>
   /// endpoint's next process, as every call does that can't reach its endpoint. It is asked again only once, since the tuery may itself be what<br/>
   /// makes each process crash.</remarks>
   internal async Task<TResult> SendTueryAsync<TResult>(Func<EndpointAddress, Task<TResult>> send)
   {
      PeerExchangeFailedException lostConnection;
      try { return await SendUntilTakenAsync(send).caf(); }
      catch(PeerExchangeFailedException failure) when(failure.IsConnectionLost) { lostConnection = failure; }

      PrepareToAskAgain(lostConnection);
      try { return await SendUntilTakenAsync(send).caf(); }
      catch(Exception failure) when(IsReportedAsNotExecuted(failure)) { throw CreateUnknownOutcomeException(lostConnection, failure); }
   }

   ///<summary>The synchronous form of <see cref="SendTueryAsync"/>, for a synchronous call: it waits on the calling thread.</summary>
   internal TResult SendTuery<TResult>(Func<EndpointAddress, TResult> send)
   {
      PeerExchangeFailedException lostConnection;
      try { return SendUntilTaken(send); }
      catch(PeerExchangeFailedException failure) when(failure.IsConnectionLost) { lostConnection = failure; }

      PrepareToAskAgain(lostConnection);
      try { return SendUntilTaken(send); }
      catch(Exception failure) when(IsReportedAsNotExecuted(failure)) { throw CreateUnknownOutcomeException(lostConnection, failure); }
   }

   ///<summary>Sends the call to the endpoint's connected process, and again to its next process each time the process certainly didn't execute<br/>
   /// it: the process rejected it because it is stopping, or couldn't be reached. Every other failure is thrown.</summary>
   async Task<TResult> SendUntilTakenAsync<TResult>(Func<EndpointAddress, Task<TResult>> send)
   {
      while(true)
      {
         var route = await _routeWait.AwaitRouteAsync(_call.Token).caf();
         try { return await send(route.Address).caf(); }
         catch(PeerExchangeFailedException rejection) when(rejection.IsPeerStopping) { _routeWait.CloseRoute(route, rejection); }
         catch(PeerExchangeFailedException failure) when(failure.IsPeerUnreachable) { _routeWait.SuspendRoute(route, failure); }
      }
   }

   ///<summary>The synchronous form of <see cref="SendUntilTakenAsync"/>.</summary>
   TResult SendUntilTaken<TResult>(Func<EndpointAddress, TResult> send)
   {
      while(true)
      {
         var route = _routeWait.AwaitRoute(_call.Token);
         try { return send(route.Address); }
         catch(PeerExchangeFailedException rejection) when(rejection.IsPeerStopping) { _routeWait.CloseRoute(route, rejection); }
         catch(PeerExchangeFailedException failure) when(failure.IsPeerUnreachable) { _routeWait.SuspendRoute(route, failure); }
      }
   }

   void PrepareToAskAgain(PeerExchangeFailedException lostConnection)
   {
      this.Log().Info($"{lostConnection.Message} A tuery only reads, so {_tessageType.FullName} is asked once more.");
      _routeWait.ResumeAfterLostConnection(lostConnection);
   }

   ///<summary>Whether <paramref name="failure"/>, with which asking a tuery again ended, says that the tuery wasn't executed. That is true of asking it<br/>
   /// again, but may not be true of the call: the endpoint may have executed the tuery before the connection was lost.</summary>
   bool IsReportedAsNotExecuted(Exception failure) => failure switch
   {
      PeerExchangeFailedException exchange    => exchange.CallerException is TessageNotExecutedException,
      OperationCanceledException cancellation => _call.IsCallCancellation(cancellation),
      _                                       => failure is TessageNotExecutedException
   };

   ///<summary>What the call fails with instead of <paramref name="failure"/> (<see cref="IsReportedAsNotExecuted"/>): it says that the tuery may have been<br/>
   /// executed, that the connection was lost, and why asking again failed.</summary>
   Exception CreateUnknownOutcomeException(PeerExchangeFailedException lostConnection, Exception failure)
   {
      if(failure is OperationCanceledException) return new RemoteCallCanceledException(mayHaveExecuted: true, _call.Token);
      var cause = failure is PeerExchangeFailedException exchange ? exchange.CallerException : failure;
      return new TessageOutcomeUnknownException($"{lostConnection.Message} The tuery was then to be asked again, which failed: {cause.Message}", cause);
   }
}
