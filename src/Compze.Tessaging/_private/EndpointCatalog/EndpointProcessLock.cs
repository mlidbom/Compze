using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging._private.EndpointCatalog;

static class EndpointProcessLockRegistrar
{
   ///<summary>Registers the endpoint's process lock: one that, when <paramref name="handOverWaitingAtMost"/> is given, has its claim ask the<br/>
   /// process holding it to hand it over, and wait at most that long, and watches for another process asking for it once it holds it.</summary>
   internal static IComponentRegistrar EndpointProcessLock(this IComponentRegistrar @this, WaitTimeout? handOverWaitingAtMost) =>
      @this.Register(Singleton.For<EndpointProcessLock>()
                              .CreatedBy((ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog,
                                          EndpointConfiguration endpoint,
                                          FatalFailures fatalFailures)
                                            => new EndpointProcessLock(catalog, endpoint, fatalFailures, handOverWaitingAtMost)));
}

///<summary>The endpoint's process lock: the enforcement of "an endpoint runs in exactly one process at a time", a process lock of the<br/>
/// domain database named for the endpoint. Acquiring registers the endpoint in the catalog (asserting loud that its name and<br/>
/// <see cref="EndpointId"/> are consistent with what the catalog remembers) and takes the lock; releasing frees it for the<br/>
/// endpoint's next process.</summary>
///<remarks>The lock is exclusivity a live holder holds — a database session of its own —<br/>
/// never a time-bounded lease: no pause, however long, can lose it. So a claim finding the lock held<br/>
/// has proof of a live holder and is refused immediately and loudly<br/>
/// (<see cref="EndpointAlreadyRunningInAnotherProcessException"/>), naming the holder — while a crashed process's lock is<br/>
/// released by the infrastructure, so the endpoint's next process claims it with no waiting and no manual cleanup.<br/>
/// Every catalog act suppresses the ambient transaction: the lock is its own act — enlisting a claim in a business<br/>
/// transaction would defer it to that transaction's commit.</remarks>
///<remarks>An endpoint that hands over between processes (<see cref="ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses"/>) claims the<br/>
/// lock asking its holder to hand it over, and waiting for it: the ask is the lock's asking lock, which the claim holds while it waits.<br/>
/// Once it holds the lock, it watches for another process asking for it, with <see cref="AskerOnceAskedAsync"/>.</remarks>
class EndpointProcessLock
{
   ///<summary>How long a watch for an ask waits between its looks: the longest a process that asks for the endpoint waits for its holder to<br/>
   /// learn of it. Each look is one statement that takes nothing.</summary>
   static readonly TimeSpan TimeBetweenTheLooksForAnAsk = TimeSpan.FromMilliseconds(500);

   readonly ITessagingSqlLayer.IEndpointCatalogSqlLayer _catalog;
   readonly EndpointConfiguration _endpoint;
   readonly FatalFailures _fatalFailures;
   readonly WaitTimeout? _handOverWaitingAtMost;

   IAsyncDisposable? _hold;
   internal bool IsHeld => Volatile.Read(ref _hold) != null &&
                           (!_fatalFailures.FirstReported.IsCompleted || !_fatalFailures.Reported.Any(it => it is EndpointProcessLockSessionLostException));

   internal string DescribeHold(IReadOnlyList<Exception> reportedFailures)
   {
      if(reportedFailures.Any(failure => failure is EndpointProcessLockSessionLostException)) return "Loss of the endpoint's process lock has been reported.";
      return IsHeld ? "The endpoint's process lock is still held according to its last confirmed state."
                    : "The endpoint cannot confirm that its process lock is held.";
   }

   internal EndpointProcessLock(ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog,
                                EndpointConfiguration endpoint,
                                FatalFailures fatalFailures,
                                WaitTimeout? handOverWaitingAtMost)
   {
      _catalog = catalog;
      _endpoint = endpoint;
      _fatalFailures = fatalFailures;
      _handOverWaitingAtMost = handOverWaitingAtMost;
   }

   ///<summary>Whether the endpoint hands over between processes: its claim asks the lock's holder to hand it over, and once it holds the<br/>
   /// lock, it hands itself over when another process asks.</summary>
   internal bool HandsOverBetweenProcesses => _handOverWaitingAtMost != null;

   ///<summary>The name of the process lock in the domain database of the endpoint named <paramref name="endpointName"/>.</summary>
   internal static string LockNameOf(string endpointName) => $"Compze.Tessaging.Endpoint:{endpointName}";

   string LockName => LockNameOf(_endpoint.Name);

   ///<summary>Claims the lock: at once, or, for an endpoint that hands over between processes, asking the process holding it to hand it<br/>
   /// over, and waiting for it. Throws <see cref="EndpointAlreadyRunningInAnotherProcessException"/> when another process still holds it.</summary>
   ///<param name="cancellationToken">Cancels a claim that waits for a hand-over, which then holds nothing.</param>
   public async Task AcquireAsync(CancellationToken cancellationToken) =>
      await TransactionScopeCe.ExecuteAsync(async () =>
      {
         await _catalog.InitAsync().caf();
         await RegisterTheEndpointInTheCatalogAsync().caf();
         //Taking the lock records its holder in the same act, so a live lock and its recorded holder are one fact: a process
         //refused here reads this holder's identity, never a blank left by a gap between taking the lock and recording it.
         if(_handOverWaitingAtMost is {} waitingAtMost) await TakeTheLockAskingItsHolderAsync(waitingAtMost, cancellationToken).caf();
         else await TakeTheLockAsync().caf();
      }, TransactionScopeOption.Suppress).caf();

   ///<summary>Takes the lock at once, or throws <see cref="EndpointAlreadyRunningInAnotherProcessException"/>, naming the live process that holds it.</summary>
   async Task TakeTheLockAsync()
   {
      if(await _catalog.TryTakeProcessLockAsync(LockName, Purpose, ReportTheLockLostWhileHeld).caf() is not {} hold)
         throw new EndpointAlreadyRunningInAnotherProcessException(
            $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is already running in another process: its process lock is held {await HeldByAsync().caf()}. "
          + "The lock is held by a live process - a dead one's lock is released by the infrastructure - so there is nothing to wait out. "
          + "An endpoint runs in exactly one process at a time; two processes claiming it is a misconfiguration, typically a double deployment. "
          + $"Processes that take the endpoint over from each other declare {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses)}.");
      KeepTheHold(hold);
   }

   ///<summary>Takes the lock asking the process that holds it to hand the endpoint over, waiting at most <paramref name="waitingAtMost"/>, or<br/>
   /// throws <see cref="EndpointAlreadyRunningInAnotherProcessException"/>, saying how the take was refused: once it asked, and how long, or<br/>
   /// without asking, as another process asked all the time it waited. <paramref name="cancellationToken"/> cancels the wait.</summary>
   async Task TakeTheLockAskingItsHolderAsync(WaitTimeout waitingAtMost, CancellationToken cancellationToken)
   {
      var take = await _catalog.TryTakeProcessLockAskingItsHolderAsync(LockName, Purpose, waitingAtMost, ReportTheLockLostWhileHeld, cancellationToken).caf();
      if(take.Hold is {} hold)
      {
         KeepTheHold(hold);
         return;
      }

      var heldBy = await HeldByAsync().caf();
      throw new EndpointAlreadyRunningInAnotherProcessException(take.TimeItAsked is {} timeItAsked
         ? $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is still running in another process, which didn't answer this process's ask to hand the endpoint over "
         + $"within the {InSeconds(timeItAsked)} this process asked: its process lock is still held {heldBy}. A process that runs the endpoint answers only if it "
         + $"declares {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses)}, and answers by running the work it declares "
         + $"with {nameof(ExactlyOnceEndpointBuilder.WhenAskedToHandOver)}, stopping, disposing its container and then releasing the lock, which may take longer: "
         + "as long as that work takes, 30 seconds to drain, and up to two minutes to dispose its container."
         : $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is still running in another process, which this process never asked to hand the endpoint over: another "
         + $"process asked for it all the {InSeconds(waitingAtMost.Value)} this one waits, and a process asks only once another's ask has ended. Its process lock "
         + $"is held {heldBy}.");

      static string InSeconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.#} seconds");
   }

   ///<summary>Keeps <paramref name="hold"/>, the hold of the lock this process took, until it releases it.</summary>
   void KeepTheHold(IAsyncDisposable hold)
   {
      _hold = hold;
      HeldByThisProcess.TryAdd(hold, 0);
   }

   ///<summary>Whom the lock is held by, as the holder it took it recorded, for a refusal: so it is held, by a live process.</summary>
   async Task<string> HeldByAsync() =>
      //The holder is recorded in the same act as taking the lock, so a live holder reads back non-null - a null here is the one
      //remaining sliver: another process took the lock this instant and has not finished recording itself yet. Named as that.
      await _catalog.ProcessLockHolderAsync(LockName).caf() ?? "by a process that took the lock this instant and is still recording itself";

   string Purpose => $"running the endpoint {_endpoint.Name}";

   ///<summary>Waits until another process asks for the endpoint, claiming it with <see cref="ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses"/>,<br/>
   /// and returns who asks, as it recorded itself. It looks every <see cref="TimeBetweenTheLooksForAnAsk"/>, with one statement that takes<br/>
   /// nothing. <paramref name="stopWatching"/> ends the wait, cutting a look under way short, with an <see cref="OperationCanceledException"/>.</summary>
   ///<remarks>A look that fails, as when the domain database can't be reached for a while, is logged, and the watch looks again: a failed<br/>
   /// look only delays a hand-over, and an endpoint that can't see an ask still serves. Losing the lock itself is what stops the endpoint, as a<br/>
   /// fatal failure. The log tells of a run of failed looks once, and again of each failure that differs, and of the look that succeeds again<br/>
   /// (<see cref="FailedLooksForAnAsk"/>).</remarks>
   internal async Task<string> AskerOnceAskedAsync(CancellationToken stopWatching) =>
      (await LookUntilAsync(foundWhatItLooksFor: asker => asker != null, stopWatching).caf())._assert().NotNull();

   ///<summary>Waits until no process asks for the endpoint any more, once one did (<see cref="AskerOnceAskedAsync"/>): as when the process<br/>
   /// that asked gave up waiting, crashed, or its start was cancelled. It looks as <see cref="AskerOnceAskedAsync"/> does, and a look that<br/>
   /// fails tells nothing either way. <paramref name="stopLooking"/> ends the wait, with an <see cref="OperationCanceledException"/>.</summary>
   internal async Task OnceNoProcessAsksAsync(CancellationToken stopLooking) =>
      await LookUntilAsync(foundWhatItLooksFor: asker => asker == null, stopLooking).caf();

   ///<summary>Looks every <see cref="TimeBetweenTheLooksForAnAsk"/> who asks for the endpoint, until a look finds what<br/>
   /// <paramref name="foundWhatItLooksFor"/> is true of, and returns that: the asker, as it recorded itself, or null when none asks. A look<br/>
   /// that fails is logged (<see cref="FailedLooksForAnAsk"/>), and doesn't count. <paramref name="stopLooking"/> ends the looks, cutting one<br/>
   /// under way short, with an <see cref="OperationCanceledException"/>.</summary>
   async Task<string?> LookUntilAsync(Func<string?, bool> foundWhatItLooksFor, CancellationToken stopLooking)
   {
      var failedLooks = new FailedLooksForAnAsk(_endpoint);
      while(true)
      {
         await Task.Delay(TimeBetweenTheLooksForAnAsk, stopLooking).caf();
         var look = await LookAsync(failedLooks, stopLooking).caf();
         if(look.Succeeded && foundWhatItLooksFor(look.Asker)) return look.Asker;
      }
   }

   ///<summary>One look of <see cref="LookUntilAsync"/> for who asks for the endpoint. A look that fails is told to <paramref name="failedLooks"/>.<br/>
   /// <paramref name="stopLooking"/> cuts the look short, with an <see cref="OperationCanceledException"/>.</summary>
   async Task<ALookForAnAsk> LookAsync(FailedLooksForAnAsk failedLooks, CancellationToken stopLooking)
   {
      try
      {
         var asker = await _catalog.WhoAsksForTheProcessLockAsync(LockName, stopLooking).caf();
         failedLooks.ALookSucceeded();
         return ALookForAnAsk.ThatFound(asker);
      }
#pragma warning disable CA1031 // One failed look of a watch that goes on: it is logged once per run of failures, and the next look comes within the interval.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         //A driver may report a statement its token cut short as a failure of its own, as SqlClient does with a SqlException.
         stopLooking.ThrowIfCancellationRequested();
         failedLooks.TellOf(failure);
         return ALookForAnAsk.ThatFailed;
      }
   }

   ///<summary>What one look for an ask (<see cref="LookAsync"/>) came to: who asks, or that none does; or that the look failed, which tells<br/>
   /// neither.</summary>
   sealed class ALookForAnAsk
   {
      internal static readonly ALookForAnAsk ThatFailed = new(succeeded: false, asker: null);

      internal static ALookForAnAsk ThatFound(string? asker) => new(succeeded: true, asker);

      ALookForAnAsk(bool succeeded, string? asker)
      {
         Succeeded = succeeded;
         Asker = asker;
      }

      ///<summary>False when the look failed, and so tells neither who asks nor that none does.</summary>
      internal bool Succeeded { get; }

      ///<summary>Who asks, as it recorded itself: null when none does, or when the look failed.</summary>
      internal string? Asker { get; }
   }

   ///<summary>The failed looks for an ask of one <see cref="LookUntilAsync"/>, which it tells the log of once per run of them,<br/>
   /// rather than twice a second: the first failure of a run, each later one that differs from the failure told before it, and the look that<br/>
   /// succeeds again. A failure differs from another when its type or its message does, so a message that holds a time or an id tells of each.</summary>
   ///<remarks>One watch looks once at a time, so its failed looks are told of one at a time.</remarks>
   sealed class FailedLooksForAnAsk
   {
      //todo:compze: Compze.Internals.SystemCE's IFailuresToldOncePerRun, the wish on topic eef92eeb9ec94391a357b76f5f1d9164, would tell the
      //   failures of any work done over and over once per run. Once Compze has it, the watch uses it, and this class goes.
      readonly EndpointConfiguration _endpoint;
      Exception? _toldLast;
      int _failedLooksInTheRun;
      readonly Stopwatch _sinceTheRunBegan = new();

      internal FailedLooksForAnAsk(EndpointConfiguration endpoint) => _endpoint = endpoint;

      ///<summary>Tells the log of <paramref name="failure"/>, a look's, if it begins a run of failed looks or differs from the failure told before it.</summary>
      internal void TellOf(Exception failure)
      {
         if(_failedLooksInTheRun++ == 0) _sinceTheRunBegan.Restart();
         if(_toldLast is {} toldLast && toldLast.GetType() == failure.GetType() && toldLast.Message == failure.Message) return;

         this.Log().Error(failure, _toldLast == null
                                      ? $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) failed to look for another process asking for it. It looks again every {TimeBetweenTheLooksForAnAsk}, and the log tells again only of a failure that differs, and of the look that succeeds."
                                      : $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) still fails to look for another process asking for it, now differently, after {_failedLooksInTheRun - 1} failed looks over {_sinceTheRunBegan.Elapsed}.");
         _toldLast = failure;
      }

      ///<summary>Tells the log that a look has succeeded, if it ends a run of failed looks.</summary>
      internal void ALookSucceeded()
      {
         if(_toldLast == null) return;
         this.Log().Info($"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) looks for another process asking for it again, after {_failedLooksInTheRun} failed looks over {_sinceTheRunBegan.Elapsed}.");
         _toldLast = null;
         _failedLooksInTheRun = 0;
      }
   }

   //Ownership belongs to the process until explicit release. If a stopping phase cannot join its writers,
   //collecting a disposed endpoint must not finalize its lock file or database connection under those writers.
   static readonly ConcurrentDictionary<IAsyncDisposable, byte> HeldByThisProcess = new(ReferenceEqualityComparer.Instance);

   public async Task ReleaseAsync()
   {
      if(_hold == null) return;
      var hold = _hold;
      _hold = null;

      //Releasing is only ending the lock's session: the recorded holder is deliberately left as it was, to be
      //overwritten by the next process's claim. A reader only reads the holder after being refused the lock - so it reads
      //it while the lock is held, never beside this freed one - which is why there is nothing to clear here.
      await hold.DisposeAsync().caf();
      HeldByThisProcess.TryRemove(hold, out _);
   }

   async Task RegisterTheEndpointInTheCatalogAsync()
   {
      var entry = await _catalog.GetEntryByNameAsync(_endpoint.Name).caf();
      if(entry == null)
      {
         await AssertTheEndpointIdIsNotRegisteredUnderAnotherNameAsync().caf();
         if(await _catalog.TryInsertEntryAsync(_endpoint.Name, _endpoint.Id, DateTime.UtcNow).caf()) return;
         //A racing process created the entry this instant; the identity asserts below still apply to it.
         entry = (await _catalog.GetEntryByNameAsync(_endpoint.Name).caf())._assert().NotNull();
      }

      State.Assert(entry.EndpointId == _endpoint.Id,
                   () => $"The endpoint name '{_endpoint.Name}' is taken in this domain database's endpoint catalog by another endpoint ({entry.EndpointId}). Endpoint names are unique per domain database: the name keys the endpoint's table-set.");
   }

   async Task AssertTheEndpointIdIsNotRegisteredUnderAnotherNameAsync()
   {
      var entryForThisId = await _catalog.GetEntryByEndpointIdAsync(_endpoint.Id).caf();
      State.Assert(entryForThisId == null,
                   () => $"Endpoint id {_endpoint.Id} is registered in this domain database's endpoint catalog under the name '{entryForThisId!.EndpointName}', but this endpoint claims the name '{_endpoint.Name}'. The name keys the endpoint's table-set: renaming an endpoint means decommissioning the old storage, never silently re-keying it.");
   }

   void ReportTheLockLostWhileHeld(Exception sessionDeath) =>
      _fatalFailures.Report(new EndpointProcessLockSessionLostException(_endpoint, sessionDeath));
}
