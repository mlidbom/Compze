using System.Collections.Concurrent;
using System.Globalization;
using System.Transactions;
using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging._private.EndpointCatalog;

static class EndpointProcessLockRegistrar
{
   ///<summary>A non-null <paramref name="handoverTimeout"/> enables process handover.<br/>
   /// The endpoint requests the lock from its holder and monitors requests after taking the lock.</summary>
   internal static IComponentRegistrar EndpointProcessLock(this IComponentRegistrar @this, WaitTimeout? handoverTimeout) =>
      @this.Register(Singleton.For<EndpointProcessLock>()
                              .CreatedBy((ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog,
                                          EndpointConfiguration endpoint,
                                          FatalFailures fatalFailures,
                                          TimeProvider clock)
                                            => new EndpointProcessLock(catalog, endpoint, fatalFailures, clock, handoverTimeout)));
}

///<summary>Enforces exclusive ownership of an endpoint across processes. The catalog pairs its<br/>
/// <see cref="EndpointId"/> with its registered endpoint name in the domain database.</summary>
/// <remarks>A dedicated database session holds the lock. A pause cannot expire it. Losing the session<br/>
/// releases it. Catalog operations suppress ambient transactions so a claim never waits for a business commit.<br/>
/// With <see cref="ExactlyOnceEndpointBuilder.EnableProcessHandover"/>, a successor holds a request lock<br/>
/// while waiting for the current process to release the endpoint. Otherwise a competing claim fails<br/>
/// immediately with <see cref="EndpointAlreadyRunningInAnotherProcessException"/>.</remarks>
class EndpointProcessLock
{
   ///<summary>Interval between polls for a handover request. Each poll runs one statement without taking the lock.</summary>
   static readonly TimeSpan HandoverRequestPollInterval = TimeSpan.FromMilliseconds(500);

   readonly ITessagingSqlLayer.IEndpointCatalogSqlLayer _catalog;
   readonly EndpointConfiguration _endpoint;
   readonly FatalFailures _fatalFailures;
   readonly TimeProvider _clock;
   readonly WaitTimeout? _handoverTimeout;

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
                                TimeProvider clock,
                                WaitTimeout? handoverTimeout)
   {
      _catalog = catalog;
      _endpoint = endpoint;
      _fatalFailures = fatalFailures;
      _clock = clock;
      _handoverTimeout = handoverTimeout;
   }

   ///<summary>Enables both requesting a handover and responding to another process's request.</summary>
   internal bool IsProcessHandoverEnabled => _handoverTimeout != null;

   ///<summary>How long a successor waits for the current process to release the endpoint.</summary>
   internal TimeSpan HandoverTimeout => _handoverTimeout._assert().NotNull().Value;

   ///<summary>The name of the process lock in the domain database of the endpoint named <paramref name="endpointName"/>.</summary>
   internal static string GetLockName(string endpointName) => $"Compze.Tessaging.Endpoint:{endpointName}";

   string LockName => GetLockName(_endpoint.Name);

   ///<summary>Claims the endpoint, requesting a handover if enabled. Throws<br/>
   /// <see cref="EndpointAlreadyRunningInAnotherProcessException"/> if another process still holds the lock.</summary>
   ///<param name="cancellationToken">Cancels a claim that waits for a handover, which then holds nothing.</param>
   public async Task AcquireAsync(CancellationToken cancellationToken) =>
      await TransactionScopeBX.ExecuteAsync(async () =>
      {
         await _catalog.InitAsync().caf();
         await RegisterEndpointAsync().caf();
         //The lock records its holder before returning the handle. EndpointProcessLock.GetHolderDescriptionAsync
         //describes when the holder record can still be absent.
         if(_handoverTimeout is {} handoverTimeout) await TakeLockWithHandoverAsync(handoverTimeout, cancellationToken).caf();
         else await TakeLockAsync().caf();
      }, TransactionScopeOption.Suppress).caf();

   ///<summary>Takes the lock at once, or throws <see cref="EndpointAlreadyRunningInAnotherProcessException"/>, naming the domain database the<br/>
   /// lock is in and the live process that holds it.</summary>
   async Task TakeLockAsync()
   {
      if(await _catalog.TryTakeProcessLockAsync(LockName, Purpose, ReportLockLoss).caf() is not {} hold)
         throw new EndpointAlreadyRunningInAnotherProcessException(
            $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is already running in another process: its process lock {await GetDatabaseDescriptionAsync().caf()} is held {await GetHolderDescriptionAsync().caf()}. "
          + "The lock is held by a live process - a dead one's lock is released by the infrastructure - so there is nothing to wait out. "
          + "An endpoint runs in exactly one process at a time; two processes claiming it is a misconfiguration, typically a double deployment. "
          + $"Processes that take the endpoint over from each other declare {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.EnableProcessHandover)}.");
      TrackLockHandle(hold);
   }

   ///<summary>Waits up to <paramref name="timeout"/> to claim the endpoint. A timeout distinguishes<br/>
   /// an unanswered request from another requester holding the request lock for the entire wait.</summary>
   async Task TakeLockWithHandoverAsync(WaitTimeout timeout, CancellationToken cancellationToken)
   {
      var take = await _catalog.TryTakeProcessLockWithHandoverAsync(LockName, Purpose, timeout, ReportLockLoss, cancellationToken).caf();
      if(take.Hold is {} hold)
      {
         TrackLockHandle(hold);
         return;
      }

      var databaseDescription = await GetDatabaseDescriptionAsync().caf();
      var holderDescription = await GetHolderDescriptionAsync().caf();
      throw new EndpointAlreadyRunningInAnotherProcessException(take.RequestDuration is {} requestDuration
         ? $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is still running in another process, which didn't respond to this process's request to hand the endpoint over "
         + $"within the {InSeconds(requestDuration)} this process gave it: its process lock {databaseDescription} is still held {holderDescription}. A process that runs the endpoint responds only if it "
         + $"declares {nameof(ExactlyOnceEndpointBuilder)}.{nameof(ExactlyOnceEndpointBuilder.EnableProcessHandover)}, and responds by running the work it declares "
         + $"with {nameof(ExactlyOnceEndpointBuilder.OnHandoverRequested)}, stopping, disposing its container and then releasing the lock, which may take longer: "
         + "as long as that work takes, 30 seconds to drain, and up to two minutes to dispose its container."
         : $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) is still running in another process, which this process never requested to hand the endpoint over: another "
         + $"process requested it all the {InSeconds(timeout.Value)} this one waits, and a process makes its request only once another's has ended. Its process lock "
         + $"{databaseDescription} is held {holderDescription}.");

      static string InSeconds(TimeSpan time) => string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.#} seconds");
   }

   ///<summary>Holds <paramref name="hold"/> until explicit release, even if the endpoint is collected.</summary>
   void TrackLockHandle(IAsyncDisposable hold)
   {
      _hold = hold;
      ProcessLockHandles.TryAdd(hold, 0);
   }

   ///<summary>Identifies the domain database and server so an operator can locate the lock.</summary>
   async Task<string> GetDatabaseDescriptionAsync() => $"in the domain database {await _catalog.GetDatabaseDescriptionAsync().caf()}";

   ///<summary>Identifies the lock holder or explains why its record may be missing.</summary>
   async Task<string> GetHolderDescriptionAsync() =>
      await _catalog.FindProcessLockHolderAsync(LockName).caf()
   ?? "by a process that hasn't recorded itself as its holder: either it took the lock this instant, or its record is gone, "
    + "as when the domain database was emptied while the process held the lock, such as by a pool that emptied the database while a test still used it";

   string Purpose => $"running the endpoint {_endpoint.Name}";

   ///<summary>Returns the requester when another process requests a handover.<br/>
   /// Failed polls delay discovery of a request. Losing the process lock itself stops the endpoint.</summary>
   internal async Task<string> AwaitHandoverRequestAsync(CancellationToken stopWatching) =>
      (await PollUntilAsync(condition: requester => requester != null, stopWatching).caf())._assert().NotNull();

   ///<summary>Waits until no process requests handover. The requester may have timed out, crashed<br/>
   /// or canceled startup. A failed poll cannot establish that the request ended.</summary>
   internal async Task AwaitHandoverRequestEndAsync(CancellationToken cancellationToken) =>
      await PollUntilAsync(condition: requester => requester == null, cancellationToken).caf();

   ///<summary>Polls at <see cref="HandoverRequestPollInterval"/> until a successful result satisfies<br/>
   /// <paramref name="condition"/>. Returns the requester or null if no request is active.</summary>
   async Task<string?> PollUntilAsync(Func<string?, bool> condition, CancellationToken cancellationToken)
   {
      var pollFailures = CreatePollFailureReporter();
      while(true)
      {
         await Task.Delay(HandoverRequestPollInterval, _clock, cancellationToken).caf();
         var result = await PollForHandoverRequestAsync(pollFailures, cancellationToken).caf();
         if(result.Succeeded && condition(result.Requester)) return result.Requester;
      }
   }

   ///<summary>Polls for a requester and reports failures to <paramref name="pollFailures"/>.</summary>
   async Task<HandoverRequestPollResult> PollForHandoverRequestAsync(IDeduplicatingFailureReporter pollFailures, CancellationToken cancellationToken)
   {
      try
      {
         var requester = await _catalog.FindProcessLockRequesterAsync(LockName, cancellationToken).caf();
         pollFailures.ReportSuccess();
         return HandoverRequestPollResult.Success(requester);
      }
#pragma warning disable CA1031 // Report repeated poll failures once and retry at the next interval.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         //A driver may report a statement its token cut short as a failure of its own, as SqlClient does with a SqlException.
         cancellationToken.ThrowIfCancellationRequested();
         pollFailures.Report(failure);
         return HandoverRequestPollResult.Failure;
      }
   }

   ///<summary>Distinguishes a failed poll from a successful poll that found no handover request.</summary>
   sealed class HandoverRequestPollResult
   {
      internal static readonly HandoverRequestPollResult Failure = new(succeeded: false, requester: null);

      internal static HandoverRequestPollResult Success(string? requester) => new(succeeded: true, requester);

      HandoverRequestPollResult(bool succeeded, string? requester)
      {
         Succeeded = succeeded;
         Requester = requester;
      }

      ///<summary>Whether the poll established the current request state.</summary>
      internal bool Succeeded { get; }

      ///<summary>The requesting process, or null if no request was found or the poll failed.</summary>
      internal string? Requester { get; }
   }

   ///<summary>Reports the first failed poll, each change of failure, and the first subsequent success.</summary>
   IDeduplicatingFailureReporter CreatePollFailureReporter() =>
      IDeduplicatingFailureReporter.New(
         onFailure: failure => this.Log().Error(failure, $"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) failed to poll for another process requesting it. It polls again every {HandoverRequestPollInterval}, and the log reports again only a failure that differs, and the first successful poll."),
         onRecovery: () => this.Log().Info($"Endpoint '{_endpoint.Name}' ({_endpoint.Id}) succeeds again in polling for another process requesting it."));

   //Ownership belongs to the process until explicit release. If a stopping phase cannot join its writers,
   //collecting a disposed endpoint must not finalize its lock file or database connection under those writers.
   static readonly ConcurrentDictionary<IAsyncDisposable, byte> ProcessLockHandles = new(ReferenceEqualityComparer.Instance);

   public async Task ReleaseAsync()
   {
      if(_hold == null) return;
      var hold = _hold;
      _hold = null;

      //The next holder overwrites the record. Only a process rejected while the lock is held reads it.
      await hold.DisposeAsync().caf();
      ProcessLockHandles.TryRemove(hold, out _);
   }

   async Task RegisterEndpointAsync()
   {
      var entry = await _catalog.GetEntryByNameAsync(_endpoint.Name).caf();
      if(entry == null)
      {
         await AssertEndpointIdAvailableAsync().caf();
         if(await _catalog.TryInsertEntryAsync(_endpoint.Name, _endpoint.Id, _clock.GetUtcNow().UtcDateTime).caf()) return;
         //A racing process created the entry this instant; the identity asserts below still apply to it.
         entry = (await _catalog.GetEntryByNameAsync(_endpoint.Name).caf())._assert().NotNull();
      }

      State.Assert(entry.EndpointId == _endpoint.Id,
                   $"The endpoint name '{_endpoint.Name}' is taken in this domain database's endpoint catalog by another endpoint ({entry.EndpointId}). Endpoint names are unique per domain database: the name keys the endpoint's table-set.");
   }

   async Task AssertEndpointIdAvailableAsync()
   {
      var existingRegistration = await _catalog.GetEntryByEndpointIdAsync(_endpoint.Id).caf();
      State.Assert(existingRegistration == null,
                   $"Endpoint id {_endpoint.Id} is registered in this domain database's endpoint catalog under the name '{existingRegistration!.EndpointName}', but this endpoint claims the name '{_endpoint.Name}'. The name keys the endpoint's table-set: renaming an endpoint means decommissioning the old storage, never silently re-keying it.");
   }

   void ReportLockLoss(Exception sessionDeath) =>
      _fatalFailures.Report(new EndpointProcessLockSessionLostException(_endpoint, sessionDeath));
}
