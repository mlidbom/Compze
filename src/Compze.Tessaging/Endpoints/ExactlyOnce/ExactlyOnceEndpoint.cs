using System.Collections.Concurrent;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Endpoints.ExactlyOnce;

///<summary>
/// The exactly-once endpoint: the <see cref="Endpoint"/> whose TessageBus rung is exactly-once. Everything the best-effort
/// endpoint has, plus the durable vertical in the domain database it joins: the inbox (receiver dedup, transactional retry), the outbox
/// (durable rows, recovery backlog, per-peer exactly-once in-order delivery streams), durable peer memory, and the
/// tommand senders (<see cref="IUnitOfWorkTommandSender"/> /
/// <see cref="IIndependentTommandSender"/>). Serves all four tessage kinds
/// unconditionally.
///
/// Built from an <see cref="ExactlyOnceEndpointDeclaration{TIdentity}"/>
/// (<see cref="IExactlyOnceEndpointDeclaration.Build"/>). Which machinery carries a given tessage is decided by the tessage's type and the
/// consistency law: a send whose handler is in the roster executes inline, in the sender's execution — exactly-once by
/// construction, no delivery machinery involved — unless the handler is deferred, when the endpoint's own inbox handles it
/// once the sender has committed, and a send whose handler lives elsewhere crosses the boundary through the durable vertical.
///</summary>
public class ExactlyOnceEndpoint : Endpoint
{
   readonly IInbox _inbox;
   readonly IOutbox _outbox;
   readonly EndpointProcessLock _processLock;
   readonly IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> _workWhenClaimed;
   readonly IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> _workWhenAskedToHandOver;
   CancellationTokenSource? _stopWatchingForAnAsk;
   Task _watchingForAnAsk = Task.CompletedTask;

   ///<summary>Cancels the work run when asked to hand over (<see cref="ExactlyOnceEndpointBuilder.WhenAskedToHandOver"/>): once no process<br/>
   /// asks for the endpoint any more, or once a stop under way is forced. Created with the watch for an ask, and disposed once it has ended.</summary>
   CancellationTokenSource? _cancelTheWorkWhenAskedToHandOver;

   ///<summary>What the work run when asked to hand over failed on, once it has run: null until then, and when it failed on nothing. The stop<br/>
   /// that waits for the watch for an ask, the hand-over's or one already under way, keeps it without forcing itself.</summary>
   Exception? _whatTheWorkWhenAskedToHandOverFailedOn;

   ///<summary>True once the endpoint's stop has joined its writers, and so left its process lock to be released once its container is<br/>
   /// disposed (<see cref="ReleaseTheProcessLockAsync"/>). A stop whose writers didn't join keeps the lock until the process ends.</summary>
   bool _theWritersHaveJoined;

   internal ExactlyOnceEndpoint(IDependencyInjectionContainer container,
                                EndpointConfiguration configuration,
                                IReadOnlyList<IEndpointAddressAnnouncer> addressAnnouncers,
                                IEndpointRegistry? endpointRegistry,
                                IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> workWhenClaimed,
                                IReadOnlyList<Func<IRootResolver, CancellationToken, Task>> workWhenAskedToHandOver)
      : base(container, configuration, addressAnnouncers, endpointRegistry)
   {
      _inbox = ServiceLocator.Resolve<IInbox>();
      _outbox = ServiceLocator.Resolve<IOutbox>();
      _processLock = ServiceLocator.Resolve<EndpointProcessLock>();
      _workWhenClaimed = workWhenClaimed;
      _workWhenAskedToHandOver = workWhenAskedToHandOver;
   }

   private protected override string DescribeProcessLock(IReadOnlyList<Exception> reportedFailures) => _processLock.DescribeHold(reportedFailures);

   ///<summary>Registers the endpoint in the domain database's endpoint catalog and claims its process lock — see<br/>
   /// <see cref="EndpointProcessLock"/>: an endpoint runs in exactly one process at a time, asserted here, before anything<br/>
   /// else touches the database. An endpoint that hands over between processes then watches for another process asking for it.</summary>
   private protected override async Task ClaimTheProcessLockAsync(CancellationToken cancellationToken)
   {
      await _processLock.AcquireAsync(cancellationToken).caf();
      if(_processLock.HandsOverBetweenProcesses) StartWatchingForAnAsk();
   }

   ///<summary>Watches, on the thread pool, for another process asking for the endpoint, and starts the stop that hands the endpoint over to<br/>
   /// it once one asks: once the work run when asked to hand over has run, if the endpoint's start has completed. With no ambient<br/>
   /// transaction: neither that work nor the stop may begin inside a unit of work, which the stop would wait for.</summary>
   void StartWatchingForAnAsk()
   {
      _stopWatchingForAnAsk = new CancellationTokenSource();
      _cancelTheWorkWhenAskedToHandOver = new CancellationTokenSource();
      var stopWatching = _stopWatchingForAnAsk.Token;
      //Never cancelled before it runs, which would fault the stop's join of it: it ends by its own token.
      //bug: The stop that HandOverOnceAskedAsync starts, and leaves running, keeps this TransactionScope as its current one, and
      //   outlives it: the stop runs with a completed scope as its ambient one. Reading Transaction.Current anywhere in the stop's own
      //   flow, outside the scopes its phases and its hand-over begin, throws InvalidOperationException ("The current TransactionScope
      //   is already complete"); nothing reads it there now. Start the stop outside this scope: in the release that makes the
      //   taggregate stores' writes asynchronous (compze-owner-rep, 2026-12-14).
      _watchingForAnAsk = Task.Run(() => TransactionScopeCe.SuppressAmbientAsync(() => HandOverOnceAskedAsync(stopWatching)), CancellationToken.None);
   }

   async Task HandOverOnceAskedAsync(CancellationToken stopWatching)
   {
      string asker;
      try
      {
         asker = await _processLock.AskerOnceAskedAsync(stopWatching).caf();
      }
      catch(OperationCanceledException) when(stopWatching.IsCancellationRequested)
      {
         return;
      }

      this.Log().Info($"Endpoint '{Name}' ({Id}) handing itself over to the process that asks for it: {asker}");
      if(HandOverAtOnceIfStillStarting()) return;
      try
      {
         _whatTheWorkWhenAskedToHandOverFailedOn = await RunTheWorkWhenAskedToHandOverAsync(stopWatching).caf();
      }
      finally
      {
         StartTheStopToHandOver();
      }
   }

   ///<summary>Runs the work declared with <see cref="ExactlyOnceEndpointBuilder.WhenAskedToHandOver"/>, in the order declared, each whatever<br/>
   /// the work before it threw, with the token of <see cref="_cancelTheWorkWhenAskedToHandOver"/>, and returns what it failed on: null when<br/>
   /// nothing. While the work runs, the endpoint looks whether a process still asks for it, until the work has ended, or until<br/>
   /// <paramref name="stopWatching"/> ends the looks, as a stop does.</summary>
   async Task<Exception?> RunTheWorkWhenAskedToHandOverAsync(CancellationToken stopWatching)
   {
      if(_workWhenAskedToHandOver.Count == 0) return null;
      var cancelTheWork = _cancelTheWorkWhenAskedToHandOver._assert().NotNull();
      //The work and the looks run at once, and both keep what they throw.
      ConcurrentQueue<Exception> failures = [];
      using var stopLooking = CancellationTokenSource.CreateLinkedTokenSource(stopWatching);
      await Task.WhenAll(RunEachWorkThenStopLookingAsync(),
                         KeepWhatItThrowsAsync(() => CancelTheWorkOnceNoProcessAsksAsync(cancelTheWork, stopLooking.Token))).caf();

      return failures.IsEmpty ? null : new AggregateException(
         $"Endpoint '{Name}' ({Id}) was asked to hand itself over to another process, and the work its declaration gives it to run when asked, with "
       + $"{nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.WhenAskedToHandOver)}, failed. The endpoint handed itself over all the same, "
       + "so work of the application's that still ran through it may have been refused, or found the endpoint's container disposed.", failures);

      async Task RunEachWorkThenStopLookingAsync()
      {
         foreach(var work in _workWhenAskedToHandOver) await KeepWhatItThrowsAsync(() => work(ServiceLocator, cancelTheWork.Token)).caf();
         await KeepWhatItThrowsAsync(stopLooking.CancelAsync).caf();
      }

      async Task KeepWhatItThrowsAsync(Func<Task> step)
      {
         try
         {
            await step().caf();
         }
#pragma warning disable CA1031 // Kept for the stop that follows, which reports it, with Stopped: the hand-over goes on whatever the work threw.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            failures.Enqueue(failure);
         }
      }
   }

   ///<summary>Cancels the work run when asked to hand over, with <paramref name="cancelTheWork"/>, once no process asks for the endpoint any<br/>
   /// more: as when the process that asked gave up waiting, so that the hand-over goes to no process, and the work only keeps the endpoint<br/>
   /// from stopping. Ends without cancelling it once <paramref name="stopLooking"/> is cancelled, as when the work has ended.</summary>
   async Task CancelTheWorkOnceNoProcessAsksAsync(CancellationTokenSource cancelTheWork, CancellationToken stopLooking)
   {
      try
      {
         await _processLock.OnceNoProcessAsksAsync(stopLooking).caf();
      }
      catch(OperationCanceledException) when(stopLooking.IsCancellationRequested)
      {
         return;
      }

      this.Log().Warning($"Endpoint '{Name}' ({Id}) cancels the work it runs when asked to hand over: no process asks for it any more, as when the process that asked gave up waiting. "
                       + "Once the work has ended, the endpoint stops all the same, as it does once asked, and the next process that claims it finds it free.");
      await cancelTheWork.CancelAsync().caf();
   }

   ///<summary>Ends the watch for an ask, if the endpoint watches, and waits for it to end, with the work run when asked to hand over, if that<br/>
   /// runs: <paramref name="stop"/> forcing itself cancels that work. Then gives <paramref name="stop"/> what the work failed on, which doesn't<br/>
   /// force it. The watch that started a hand-over's stop has ended as it started it, its work too.</summary>
   private protected override async Task StopWatchingForAnAskAsync(LocalTessagingEngine.Stopping stop)
   {
      if(_stopWatchingForAnAsk is not {} stopWatching) return;
      var cancelTheWork = _cancelTheWorkWhenAskedToHandOver._assert().NotNull();
      await stopWatching.CancelAsync().caf();
      var cancellingTheWorkWhenForced = stop.CancelledWhenForced.Register(cancelTheWork.Cancel);
      //refactor: A stop that the work run when asked to hand over begins itself, by awaiting IEndpoint.StopAsync or the endpoint's
      //   disposal, waits here for that work, which waits for the stop: a deadlock until the stop's 30-second grace and 5-second final
      //   join have run out, when the stop's TimeoutException fails the work, and the stop goes on. It is documented on
      //   ExactlyOnceEndpointBuilder.WhenAskedToHandOver, not refused: refusing it would need an async-local mark of the work, which
      //   work that it starts and doesn't await would carry too (compze-owner-rep's review, 2026-12-10).
      await _watchingForAnAsk.caf(ConfigureAwaitOptions.SuppressThrowing);
      await cancellingTheWorkWhenForced.DisposeAsync().caf();
      if(_whatTheWorkWhenAskedToHandOverFailedOn is {} failure) stop.KeepWithoutForcing(failure);
      await _watchingForAnAsk.caf();
      stopWatching.Dispose();
      cancelTheWork.Dispose();
   }

   ///<summary>Runs the work declared with <see cref="ExactlyOnceEndpointBuilder.WhenClaimed"/>, in the order declared.</summary>
   private protected override async Task RunTheWorkWhenClaimedAsync(CancellationToken cancellationToken)
   {
      foreach(var work in _workWhenClaimed) await work(ServiceLocator, cancellationToken).caf();
   }

   ///<summary>Joins self-sent admissions and, when all writer joins succeeded, closes the tommand runner and leaves the process lock to be<br/>
   /// released once the endpoint's container is disposed (<see cref="ReleaseTheProcessLockAsync"/>). See<br/>
   /// <see cref="IInbox.StopAdmittingTessagesSentToItselfAsync"/>.</summary>
   private protected override async Task FinishProcessOwnershipAsync(bool writersJoined, Action<string> reportStopPhase)
   {
      reportStopPhase("joining the admissions of the tessages it sent itself");
      await _inbox.StopAdmittingTessagesSentToItselfAsync(unitsOfWork => reportStopPhase(WaitingForTheApplicationsOwn(unitsOfWork))).caf();
      if(!writersJoined) return;

      reportStopPhase("closing its tommand runner");
      await _inbox.CloseTommandRunnerAfterJoiningAsync().caf();
      _theWritersHaveJoined = true;
   }

   ///<summary>Disposes the endpoint's container, which then releases the process lock, once the phases of a stop that hands the endpoint<br/>
   /// over have joined its writers: what the container holds alone, such as a memory image state store's lock, is then free once another<br/>
   /// process can claim the endpoint. The disposal's failure fails the stop.</summary>
   private protected override async Task HandOverAsync(Action<string> reportStopPhase)
   {
      if(!_theWritersHaveJoined) return;
      reportStopPhase("disposing its container, to hand the endpoint over");
      await DisposeTheContainerOnceAsync(reportStopPhase).caf();
   }

   private protected override async Task ReleaseTheProcessLockAsync(Action<string> reportStep)
   {
      if(!_theWritersHaveJoined) return;
      reportStep("releasing its process lock");
      await _processLock.ReleaseAsync().caf();
   }

   ///<summary>The phase of the stop that waits for <paramref name="unitsOfWork"/>, units of work the application runs itself, each<br/>
   /// described by what it sent the endpoint: with what the application should do about them.</summary>
   static string WaitingForTheApplicationsOwn(IReadOnlyList<string> unitsOfWork) =>
      $"waiting for units of work that the application runs itself to end: {string.Join("; ", unitsOfWork)}. The endpoint's stop cancels and joins "
    + $"the units of work the endpoint runs, but not those the application runs itself, such as through {nameof(IIndependentLocalTypermediaNavigator)} "
    + $"or {nameof(IIndependentTommandSender)}: of those it waits for each that sent the endpoint a tessage, since it keeps its process lock until "
    + "that tessage's row is written or rolled back. Stop that work, or wait for it to end, before stopping the endpoint";

   ///<summary>The inbox opens, handling nothing yet, and the outbox's durable storage initializes, in the listening phase — before any<br/>
   /// endpoint in the host starts sending, so the sending phase's connection delivery streams can load their recovery backlogs from it.</summary>
   private protected override async Task StartTheDurableVerticalAsync(CancellationToken cancellationToken) => await Task.WhenAll(_inbox.OpenAsync(cancellationToken), _outbox.StartAsync()).caf();

   private protected override void StartHandling() => _inbox.StartHandling();

   private protected override async Task StopTheDurableVerticalAsync() => await _outbox.StopAsync().caf();

   ///<summary>Waits for the inbox to finish handling every received tessage it can, and stops its handling, before the process<br/>
   /// lock is released and the container is torn down — see <see cref="IInbox.DrainAndStopHandlingAsync"/>.</summary>
   private protected override async Task DrainTheInboxAsync(CancellationToken cancellationToken) => await _inbox.DrainAndStopHandlingAsync(cancellationToken).caf();

   private protected override CancellationTokenRegistration StopHandlingInTheInboxWhenCancelled(CancellationToken cancellationToken) => _inbox.StopHandlingWhenCancelled(cancellationToken);
}
