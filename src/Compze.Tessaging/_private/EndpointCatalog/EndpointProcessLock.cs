using System.Collections.Concurrent;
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
         _hold = _handOverWaitingAtMost is {} waitingAtMost
                    ? await _catalog.TryTakeProcessLockAskingItsHolderAsync(LockName, Purpose, waitingAtMost, ReportTheLockLostWhileHeld, cancellationToken).caf()
                    : await _catalog.TryTakeProcessLockAsync(LockName, Purpose, ReportTheLockLostWhileHeld).caf();
         if(_hold == null) await ThrowRefusedBecauseALiveProcessHoldsTheLockAsync().caf();
         else HeldByThisProcess.TryAdd(_hold, 0);
      }, TransactionScopeOption.Suppress).caf();

   string Purpose => $"running the endpoint {_endpoint.Name}";

   ///<summary>Waits until another process asks for the endpoint, claiming it with <see cref="ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses"/>,<br/>
   /// and returns who asks, as it recorded itself. It looks every <see cref="TimeBetweenTheLooksForAnAsk"/>, with one statement that takes<br/>
   /// nothing. <paramref name="stopWatching"/> ends the wait, with an <see cref="OperationCanceledException"/>.</summary>
   ///<remarks>A look that fails, as when the domain database can't be reached for a moment, is logged, and the watch looks again: a failed<br/>
   /// look only delays a hand-over. Losing the lock itself is what stops the endpoint, as a fatal failure.</remarks>
   internal async Task<string> AskerOnceAskedAsync(CancellationToken stopWatching)
   {
      while(true)
      {
         await Task.Delay(TimeBetweenTheLooksForAnAsk, stopWatching).caf();
         if(await WhoAsksAsync().caf() is {} asker) return asker;
      }
   }

   ///<summary>Who asks for the endpoint, as one look of <see cref="AskerOnceAskedAsync"/> finds: null when none does, or when the look failed,<br/>
   /// which it logs.</summary>
   async Task<string?> WhoAsksAsync()
   {
      try
      {
         return await _catalog.WhoAsksForTheProcessLockAsync(LockName).caf();
      }
#pragma warning disable CA1031 // One failed look of a watch that goes on: it is logged, and the next look comes within the interval.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         this.Log().Error(failure, $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) failed to look for another process asking for it. It looks again in {TimeBetweenTheLooksForAnAsk}.");
         return null;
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

   async Task ThrowRefusedBecauseALiveProcessHoldsTheLockAsync()
   {
      var holder = await _catalog.ProcessLockHolderAsync(LockName).caf();
      //The holder is recorded in the same act as taking the lock, so a live holder reads back non-null - a null here is the one
      //remaining sliver: another process took the lock this instant and has not finished recording itself yet. Named as that.
      var heldBy = holder ?? "by a process that took the lock this instant and is still recording itself";
      throw new EndpointAlreadyRunningInAnotherProcessException(_handOverWaitingAtMost is {} waitedAtMost
         ? $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is still running in another process: this one asked it to hand the endpoint over, and waited {waitedAtMost} for it, "
         + $"but its process lock is still held {heldBy}. A process hands the endpoint over when asked only if it declares {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses)} too, "
         + "and only once it has stopped and disposed its container, which may take 30 seconds and more: wait at least that long."
         : $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is already running in another process: its process lock is held {heldBy}. "
         + "The lock is held by a live process - a dead one's lock is released by the infrastructure - so there is nothing to wait out. "
         + "An endpoint runs in exactly one process at a time; two processes claiming it is a misconfiguration, typically a double deployment. "
         + $"Processes that take the endpoint over from each other declare {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses)}.");
   }

   void ReportTheLockLostWhileHeld(Exception sessionDeath) =>
      _fatalFailures.Report(new EndpointProcessLockSessionLostException(_endpoint, sessionDeath));
}
