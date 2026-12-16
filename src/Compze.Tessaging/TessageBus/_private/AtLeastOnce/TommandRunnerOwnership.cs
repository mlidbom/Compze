using System.Text.Json;
using Compze.Threading.ResourceAccess;
using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Threading.Interprocess;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The right to run outside work for this endpoint and store. The machine-local lock covers the whole
/// lifetime of every delegate. The durable generation fences database transitions, including after a lost
/// database session. A generation closed after joining the delegates can be replaced on any machine.</summary>
sealed class TommandRunnerOwnership(ITessagingSqlLayer.IInboxSqlLayer storage, EndpointId endpointId, TommandRunnerLockDomain lockDomain)
{
   readonly ITessagingSqlLayer.IInboxSqlLayer _storage = storage;
   readonly TommandRunnerLockDomain _lockDomain = lockDomain;
   readonly EndpointId _endpointId = endpointId;
   readonly Guid _generation = Guid.NewGuid();
   IProcessLockHold? _runnerLock;
   //A failed stop can leave a writer alive. Only a joined close or process death releases its OS hold.
   static readonly IThreadShared<HashSet<IProcessLockHold>> HeldByThisProcess = IThreadShared.New(new HashSet<IProcessLockHold>());

   internal Guid Generation => _generation;

   internal async Task OpenAsync(CancellationToken cancellationToken)
   {
      var initial = await TransactionScopeBX.ExecuteAsync(async () =>
      {
         if(await ReadLockedAsync(forUpdate: true, cancellationToken).caf() is {} existing) return existing;
         var fresh = new Ownership(Guid.NewGuid(), null, null, null, null);
         await WriteAsync(fresh, creating: true, cancellationToken).caf();
         return fresh;
      }).caf();

      var directory = _lockDomain.Directory();
      var domain = await _lockDomain.OpenAsync(cancellationToken).caf();
      var machine = await TommandRunnerLockDomain.MachineIdAsync(cancellationToken).caf();
      var runnerLockName = $"{_endpointId}-{initial.StoreId:N}";
      var purpose = $"running at-least-once tommands of endpoint {_endpointId}";
      var runnerLock = await _lockDomain.TakeRunnerLockAsync(runnerLockName, purpose, cancellationToken).caf();
      try
      {
         var earlierVersionsDomain = await _lockDomain.EarlierVersions().IdAsync(cancellationToken).caf();
         using var earlierVersionsRunnerLock = initial.IsOpenIn(earlierVersionsDomain, machine)
                                                  ? await _lockDomain.EarlierVersions().TryTakeTheRunnerLockAsync(runnerLockName, purpose, cancellationToken).caf()
                                                  : null;
         await TransactionScopeBX.ExecuteAsync(async () =>
         {
            var owner = (await ReadLockedAsync(forUpdate: true, cancellationToken).caf())._assert().NotNull();
            State.Assert(owner.StoreId == initial.StoreId);
            //An earlier version's generation on this machine is its process's: while this one holds that version's runner lock, the process is dead.
            var isADeadEarlierVersionsGeneration = earlierVersionsRunnerLock != null && owner.IsOpenIn(earlierVersionsDomain, machine);
            State.Assert(owner.Generation == null || owner.IsFrom(domain, machine) || isADeadEarlierVersionsGeneration, () =>
               $"Endpoint {_endpointId} has an unclosed tommand runner generation {owner.Generation} on {owner.Location}. " +
               (owner.IsOpenIn(earlierVersionsDomain, machine)
                   ? "An earlier version of Tessaging, before 0.40.0-alpha, runs it on this machine: stop that process, then start this one. "
                   : $"Its lock domain is {owner.Domain}, while this process sees {domain} in {directory.FullName}. " +
                     "Restart under the previous account with its original machine-local directory or restore that persistent volume. " +
                     "Complete a clean endpoint stop there before moving it. If that host was lost, verify externally that its work has ended before administrative recovery."));
            await WriteAsync(owner.Opened(domain, machine, _generation), false, cancellationToken).caf();
         }).caf();
         _runnerLock = runnerLock;
         HeldByThisProcess.Locked(it => it.Add(runnerLock));
      }
      catch
      {
         runnerLock.Dispose();
         throw;
      }
   }

   ///<summary>Journal steps share the runner row until commit. A takeover or close must wait for them all.<br/>
   /// Only <see cref="OpenAsync"/> and <see cref="CloseAfterJoiningAsync"/> may write the row.</summary>
   internal async Task AssertCurrentInTransactionAsync(CancellationToken cancellationToken)
   {
      var owner = await ReadLockedAsync(forUpdate: false, cancellationToken).caf();
      State.Assert(owner?.Generation == _generation, $"This process no longer owns endpoint {_endpointId}'s tommand runner generation {_generation}.");
   }

   ///<summary>Closes the generation, then releases the runner lock.</summary>
   internal async Task CloseAfterJoiningAsync()
   {
      if(_runnerLock is not {} runnerLock) return;
      await TransactionScopeBX.ExecuteAsync(async () =>
      {
         var owner = (await ReadLockedAsync(forUpdate: true, CancellationToken.None).caf())._assert().NotNull();
         State.Assert(owner.Generation == _generation);
         await WriteAsync(owner.Closed(), false, CancellationToken.None).caf();
      }).caf();
      runnerLock.Dispose();
      HeldByThisProcess.Locked(it => it.Remove(runnerLock));
      _runnerLock = null;
   }

   async Task<Ownership?> ReadLockedAsync(bool forUpdate, CancellationToken cancellationToken) =>
      await _storage.LockAndReadRunnerAsync(forUpdate, cancellationToken).caf() is {} json ? JsonSerializer.Deserialize<Ownership>(json)._assert().NotNull() : null;

   Task WriteAsync(Ownership owner, bool creating, CancellationToken cancellationToken) =>
      _storage.WriteRunnerAsync(JsonSerializer.Serialize(owner), creating, cancellationToken);

   sealed class Ownership(Guid storeId, Guid? domain, Guid? generation, string? location, string? machine)
   {
      public Guid StoreId { get; } = storeId;
      public Guid? Domain { get; } = domain;
      public Guid? Generation { get; } = generation;
      public string? Location { get; } = location;
      public string? Machine { get; } = machine;

      internal bool IsFrom(Guid domainId, string? machineId) => Domain == domainId && Machine == machineId;

      ///<summary>True if a generation is open, from <paramref name="domainId"/> on <paramref name="machineId"/>: false for no domain.</summary>
      internal bool IsOpenIn(Guid? domainId, string? machineId) => Generation != null && domainId is {} domain && IsFrom(domain, machineId);

      internal Ownership Opened(Guid domainId, string? machineId, Guid generationId) => new(StoreId, domainId, generationId, $"{Environment.MachineName} ({Environment.UserName})", machineId);
      internal Ownership Closed() => new(StoreId, Domain, null, Location, Machine);
   }
}
