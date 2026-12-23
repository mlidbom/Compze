using System.Collections.Concurrent;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageBus._private.GoneTypes;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Endpoints.ExactlyOnce;

///<summary>
/// The exactly-once endpoint: the <see cref="Endpoint"/> whose TessageBus rung is exactly-once. Everything the best-effort
/// endpoint has, plus the durable vertical in the domain database it joins: the inbox (receiver dedup, transactional retry), the outbox
/// (durable rows, recovery backlog, per-peer exactly-once in-order delivery streams), durably stored known peers, and the
/// tommand senders (<see cref="IUnitOfWorkTommandSender"/> /
/// <see cref="IIndependentTommandSender"/>). Serves all four tessage kinds
/// unconditionally.
///
/// Built from an <see cref="ExactlyOnceEndpointDeclaration{TIdentity}"/>
/// (<see cref="IExactlyOnceEndpointDeclaration.Build"/>). Which machinery carries a given tessage is decided by the tessage's type and the
/// consistency law: a send whose handler is in the handler map executes inline, in the sender's execution — exactly-once by
/// construction, no delivery machinery involved — unless the handler is deferred, when the endpoint's own inbox handles it
/// once the sender has committed, and a send whose handler lives elsewhere crosses the boundary through the durable vertical.
///</summary>
public class ExactlyOnceEndpoint : Endpoint
{
   readonly IInbox _inbox;
   readonly IOutbox _outbox;
   readonly GoneTypesGuard _goneTypesGuard;
   readonly EndpointProcessLock _processLock;
   readonly IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> _claimCallbacks;
   readonly IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> _handoverRequestCallbacks;
   CancellationTokenSource? _handoverMonitoringCancellation;
   Task _handoverMonitor = Task.CompletedTask;

   ///<summary>Cancels the work run when requested to hand over (<see cref="ExactlyOnceEndpointBuilder.OnHandoverRequested"/>): once no process<br/>
   /// requests the endpoint any more, or once a stop under way is forced. Created with the watch for a request, and disposed once it has ended.</summary>
   CancellationTokenSource? _handoverCallbackCancellation;

   ///<summary>What the work run when requested to hand over failed on, once it has run: null until then, and when it failed on nothing. The stop<br/>
   /// that waits for the watch for a request, the handover's or one already under way, retains it without forcing itself.</summary>
   Exception? _handoverCallbackFailure;

   ///<summary>True once the endpoint's stop has joined its writers, and so left its process lock to be released once its container is<br/>
   /// disposed (<see cref="ReleaseProcessLockAsync"/>). A stop whose writers didn't join holds the lock until the process ends.</summary>
   bool _writersJoined;

   internal ExactlyOnceEndpoint(IDependencyInjectionContainer container,
                                EndpointConfiguration configuration,
                                IReadOnlyList<IEndpointAddressAnnouncer> addressAnnouncers,
                                IEndpointRegistry? endpointRegistry,
                                IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> claimCallbacks,
                                IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> handoverRequestCallbacks)
      : base(container, configuration, addressAnnouncers, endpointRegistry)
   {
      _inbox = ServiceLocator.Resolve<IInbox>();
      _outbox = ServiceLocator.Resolve<IOutbox>();
      _goneTypesGuard = ServiceLocator.Resolve<GoneTypesGuard>();
      _processLock = ServiceLocator.Resolve<EndpointProcessLock>();
      _claimCallbacks = claimCallbacks;
      _handoverRequestCallbacks = handoverRequestCallbacks;
   }

   private protected override string DescribeProcessLock(IReadOnlyList<Exception> reportedFailures) => _processLock.DescribeHold(reportedFailures);

   ///<summary>Registers the endpoint in the domain database's endpoint catalog and claims its process lock — see<br/>
   /// <see cref="EndpointProcessLock"/>: an endpoint runs in exactly one process at a time, asserted here, before anything<br/>
   /// else touches the database. An endpoint that hands over between processes then watches for another process requesting it.</summary>
   private protected override async Task ClaimProcessLockAsync(CancellationToken cancellationToken)
   {
      await _processLock.AcquireAsync(cancellationToken).caf();
      if(_processLock.IsProcessHandoverEnabled) StartHandoverMonitoring();
   }

   ///<summary>Watches, on the thread pool, for another process requesting the endpoint, and starts the stop that hands the endpoint over to<br/>
   /// it once one does: once the work run when requested to hand over has run, if the endpoint's start has completed. That work, whatever<br/>
   /// it starts and leaves running, and the stop inherit nothing from what started the endpoint, and are inside no<br/>
   /// <see cref="System.Transactions.TransactionScope"/>.</summary>
   void StartHandoverMonitoring()
   {
      _handoverMonitoringCancellation = new CancellationTokenSource();
      _handoverCallbackCancellation = new CancellationTokenSource();
      var stopWatching = _handoverMonitoringCancellation.Token;
      //Never cancelled before it runs, which would fault the stop's join of it: it ends by its own token.
      _handoverMonitor = ExecutionContext.RunWithFlowSuppressedAsync(() => Task.Run(() => HandOverOnRequestAsync(stopWatching), CancellationToken.None));
   }

   async Task HandOverOnRequestAsync(CancellationToken stopWatching)
   {
      string requester;
      try
      {
         requester = await _processLock.AwaitHandoverRequestAsync(stopWatching).caf();
      }
      catch(OperationCanceledException) when(stopWatching.IsCancellationRequested)
      {
         return;
      }

      this.Log().Info($"Endpoint '{Name}' ({Id}) handing itself over to the process that requests it: {requester}");
      ExpectSuccessor(_processLock.HandoverTimeout);
      if(TryHandOverDuringStartup()) return;
      try
      {
         _handoverCallbackFailure = await RunHandoverRequestCallbacksAsync(stopWatching).caf();
      }
      finally
      {
         StartHandoverStop();
      }
   }

   ///<summary>Runs the work declared with <see cref="ExactlyOnceEndpointBuilder.OnHandoverRequested"/>, in the order declared, each whatever<br/>
   /// the work before it threw, with the token of <see cref="_handoverCallbackCancellation"/>, and returns what it failed on: null when<br/>
   /// nothing. While the work runs, the endpoint polls whether a process still requests it, until the work has ended, or until<br/>
   /// <paramref name="stopWatching"/> ends the polling, as a stop does.</summary>
   async Task<Exception?> RunHandoverRequestCallbacksAsync(CancellationToken stopWatching)
   {
      if(_handoverRequestCallbacks.Count == 0) return null;
      var callbackCancellation = _handoverCallbackCancellation._assert().NotNull();
      //Handover callbacks and polling run concurrently. Collect failures from both.
      ConcurrentQueue<Exception> failures = [];
      using var pollCancellation = CancellationTokenSource.CreateLinkedTokenSource(stopWatching);
      await Task.WhenAll(RunCallbacksAndStopPollingAsync(),
                         CollectFailureAsync(() => CancelCallbacksOnRequestEndAsync(callbackCancellation, pollCancellation.Token))).caf();

      return failures.IsEmpty ? null : new AggregateException(
         $"Endpoint '{Name}' ({Id}) was requested to hand itself over to another process, and the work its declaration gives it to run when requested to, with "
       + $"{nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.OnHandoverRequested)}, failed. The endpoint handed itself over all the same, "
       + "so work of the application's that still ran through it may have been rejected, or found the endpoint's container disposed.", failures);

      async Task RunCallbacksAndStopPollingAsync()
      {
         foreach(var work in _handoverRequestCallbacks) await CollectFailureAsync(() => work(ServiceLocator, callbackCancellation.Token)).caf();
         await CollectFailureAsync(pollCancellation.CancelAsync).caf();
      }

      async Task CollectFailureAsync(Func<Task> step)
      {
         try
         {
            await step().caf();
         }
#pragma warning disable CA1031 // Collect callback failures for IEndpoint.Stopped and continue the handover.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            failures.Enqueue(failure);
         }
      }
   }

   ///<summary>Cancels the work run when requested to hand over, with <paramref name="callbackCancellation"/>, once no process requests the endpoint any<br/>
   /// more: as when the process that requested it gave up waiting, so that the handover goes to no process, and the work only prevents the endpoint<br/>
   /// from stopping. Ends without cancelling it once <paramref name="pollCancellation"/> is cancelled, as when the work has ended.</summary>
   async Task CancelCallbacksOnRequestEndAsync(CancellationTokenSource callbackCancellation, CancellationToken pollCancellation)
   {
      try
      {
         await _processLock.AwaitHandoverRequestEndAsync(pollCancellation).caf();
      }
      catch(OperationCanceledException) when(pollCancellation.IsCancellationRequested)
      {
         return;
      }

      this.Log().Warning($"Endpoint '{Name}' ({Id}) cancels the work it runs when requested to hand over: no process requests it any more, as when the process that requested it gave up waiting. "
                       + "Once the work has ended, the endpoint stops all the same, as it does once requested to, and the next process that claims it finds it free.");
      await callbackCancellation.CancelAsync().caf();
   }

   ///<summary>Ends the watch for a request, if the endpoint watches, and waits for it to end, with the work run when requested to hand over, if that<br/>
   /// runs: <paramref name="stop"/> forcing itself cancels that work. Then gives <paramref name="stop"/> what the work failed on, which doesn't<br/>
   /// force it. The watch that started a handover's stop has ended as it started it, its work too.</summary>
   private protected override async Task StopHandoverMonitoringAsync(LocalTessagingEngine.StopOperation stop)
   {
      if(_handoverMonitoringCancellation is not {} stopWatching) return;
      var callbackCancellation = _handoverCallbackCancellation._assert().NotNull();
      await stopWatching.CancelAsync().caf();
      var forcedStopRegistration = stop.ForcedStopToken.Register(callbackCancellation.Cancel);
      //refactor: A handover callback that awaits IEndpoint.StopAsync or endpoint disposal waits for a stop
      //   that is itself waiting for the callback. Only the stop timeout breaks the deadlock, after the 30-second
      //   grace period and five-second final join. ExactlyOnceEndpointBuilder.OnHandoverRequested documents
      //   this restriction. An async-local guard would also affect work started and left running by the callback.
      await _handoverMonitor.caf(ConfigureAwaitOptions.SuppressThrowing);
      await forcedStopRegistration.DisposeAsync().caf();
      if(_handoverCallbackFailure is {} failure) stop.RecordFailureWithoutForcingStop(failure);
      await _handoverMonitor.caf();
      stopWatching.Dispose();
      callbackCancellation.Dispose();
   }

   ///<summary>Runs the work declared with <see cref="ExactlyOnceEndpointBuilder.OnClaimed"/>, in the order declared.</summary>
   private protected override async Task RunClaimCallbacksAsync(CancellationToken cancellationToken)
   {
      foreach(var work in _claimCallbacks) await work(ServiceLocator, cancellationToken).caf();
   }

   ///<summary>Joins self-sent admissions and, when all writer joins succeeded, closes the tommand runner and leaves the process lock to be<br/>
   /// released once the endpoint's container is disposed (<see cref="ReleaseProcessLockAsync"/>). See<br/>
   /// <see cref="IInbox.CloseSelfSendAdmissionAsync"/>.</summary>
   private protected override async Task FinishProcessOwnershipAsync(bool writersJoined, Action<string> reportStopPhase)
   {
      reportStopPhase("joining the admissions of the tessages it sent itself");
      await _inbox.CloseSelfSendAdmissionAsync(unitsOfWork => reportStopPhase(DescribePendingApplicationUnitsOfWork(unitsOfWork))).caf();
      if(!writersJoined) return;

      reportStopPhase("closing its tommand runner");
      await _inbox.CloseTommandRunnerAfterJoiningAsync().caf();
      _writersJoined = true;
   }

   ///<summary>Disposes the endpoint's container, which then releases the process lock, once the phases of a stop that hands the endpoint<br/>
   /// over have joined its writers: what the container holds alone, such as a memory image state store's lock, is then free once another<br/>
   /// process can claim the endpoint. The disposal's failure fails the stop.</summary>
   private protected override async Task HandOverAsync(Action<string> reportStopPhase)
   {
      if(!_writersJoined) return;
      reportStopPhase("disposing its container, to hand the endpoint over");
      await DisposeContainerOnceAsync(reportStopPhase).caf();
   }

   private protected override async Task ReleaseProcessLockAsync(Action<string> reportStep)
   {
      if(!_writersJoined) return;
      reportStep("releasing its process lock");
      await _processLock.ReleaseAsync().caf();
   }

   ///<summary>The phase of the stop that waits for <paramref name="unitsOfWork"/>, units of work the application runs itself, each<br/>
   /// described by what it sent the endpoint: with what the application should do about them.</summary>
   static string DescribePendingApplicationUnitsOfWork(IReadOnlyList<string> unitsOfWork) =>
      $"waiting for units of work that the application runs itself to end: {string.Join("; ", unitsOfWork)}. The endpoint's stop cancels and joins "
    + $"the units of work the endpoint runs, but not those the application runs itself, such as through {nameof(IIndependentLocalTypermediaNavigator)} "
    + $"or {nameof(IIndependentTommandSender)}: of those it waits for each that sent the endpoint a tessage, since it holds its process lock until "
    + "that tessage's row is written or rolled back. Stop that work, or wait for it to end, before stopping the endpoint";

   ///<summary>The inbox opens, handling nothing yet, and the outbox's durable storage initializes, in the listening phase — before any<br/>
   /// endpoint in the host starts sending, so the sending phase's connection delivery streams can load their recovery backlogs from it.<br/>
   /// The start fails before the endpoint does anything with the tessages it still has to send, handle or publish, if the type of any of<br/>
   /// them is gone from its code (<see cref="GoneTypesGuard"/>): the earlier version can then go on with them.</summary>
   private protected override async Task OpenInboxAndStartOutboxAsync(CancellationToken cancellationToken)
   {
      await _inbox.OpenAsync(cancellationToken).caf();
      var unhandled = await _inbox.GetUnhandledTessagesAsync(cancellationToken).caf();
      await _goneTypesGuard.AssertNoPendingTessageTypeIsGoneAsync(unhandled, cancellationToken).caf();
      _inbox.Recover(unhandled);
      await _outbox.StartAsync().caf();
   }

   private protected override void StartHandling() => _inbox.StartHandling();

   private protected override Task StopOutboxAsync() => _outbox.StopAsync();

   ///<summary>Waits for the inbox to finish handling every received tessage it can, and stops its handling, before the process<br/>
   /// lock is released and the container is torn down — see <see cref="IInbox.DrainAndStopHandlingAsync"/>.</summary>
   private protected override async Task DrainInboxAsync(CancellationToken cancellationToken) => await _inbox.DrainAndStopHandlingAsync(cancellationToken).caf();

   private protected override CancellationTokenRegistration RegisterInboxStopOnCancellation(CancellationToken cancellationToken) => _inbox.StopHandlingWhenCancelled(cancellationToken);
}
