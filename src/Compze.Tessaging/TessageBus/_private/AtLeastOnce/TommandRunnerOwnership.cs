using System.Text.Json;
using Compze.Threading.ResourceAccess;
using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Internals.SystemCE.TransactionsCE;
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
   TommandRunnerLockDomain.RunnerLock? _runnerLock;
   //A failed stop can leave a writer alive. Only a joined close or process death releases its OS hold.
   static readonly IThreadShared<HashSet<TommandRunnerLockDomain.RunnerLock>> HeldByThisProcess = IThreadShared.New(new HashSet<TommandRunnerLockDomain.RunnerLock>());

   internal Guid Generation => _generation;

   internal async Task OpenAsync(CancellationToken cancellationToken)
   {
      var initial = await TransactionScopeCe.ExecuteAsync(async () =>
      {
         if(await ReadLockedAsync(cancellationToken).caf() is {} existing) return existing;
         var fresh = new Ownership(Guid.NewGuid(), null, null, null, null);
         await WriteAsync(fresh, creating: true, cancellationToken).caf();
         return fresh;
      }).caf();

      var directory = _lockDomain.Directory();
      var domain = await _lockDomain.OpenAsync(cancellationToken).caf();
      var machine = await TommandRunnerLockDomain.MachineIdAsync(cancellationToken).caf();
      var runnerLock = await _lockDomain.TakeRunnerLockAsync($"{_endpointId}-{initial.StoreId:N}", $"running at-least-once tommands of endpoint {_endpointId}", cancellationToken).caf();
      try
      {
         await TransactionScopeCe.ExecuteAsync(async () =>
         {
            var owner = (await ReadLockedAsync(cancellationToken).caf())._assert().NotNull();
            State.Assert(owner.StoreId == initial.StoreId);
            State.Assert(owner.Generation == null || owner.IsFrom(domain, machine), () =>
               $"Endpoint {_endpointId} has an unclosed tommand runner generation {owner.Generation} on {owner.Location}. " +
               $"Its lock domain is {owner.Domain}, while this process sees {domain} in {directory.FullName}. " +
               "Restart under the previous account with its original machine-local directory or restore that persistent volume. " +
               "Complete a clean endpoint stop there before moving it. If that host was lost, verify externally that its work has ended before administrative recovery.");
            await WriteAsync(owner.Opened(domain, machine, _generation), false, cancellationToken).caf();
         }).caf();
         _runnerLock = runnerLock;
         HeldByThisProcess.Locked(it => it.Add(runnerLock));
      }
      catch
      {
         runnerLock.Release();
         throw;
      }
   }

   ///<summary>Holds the runner row in the caller's short transaction until its attempt transition commits.</summary>
   internal async Task AssertCurrentInTransactionAsync(CancellationToken cancellationToken)
   {
      var owner = await ReadLockedAsync(cancellationToken).caf();
      State.Assert(owner?.Generation == _generation, () => $"This process no longer owns endpoint {_endpointId}'s tommand runner generation {_generation}.");
   }

   ///<summary>Closes the generation, then releases the runner lock and deletes its files.</summary>
   internal async Task CloseAfterJoiningAsync()
   {
      if(_runnerLock is not {} runnerLock) return;
      await TransactionScopeCe.ExecuteAsync(async () =>
      {
         var owner = (await ReadLockedAsync(CancellationToken.None).caf())._assert().NotNull();
         State.Assert(owner.Generation == _generation);
         await WriteAsync(owner.Closed(), false, CancellationToken.None).caf();
      }).caf();
      await runnerLock.ReleaseAndDeleteAsync().caf();
      HeldByThisProcess.Locked(it => it.Remove(runnerLock));
      _runnerLock = null;
   }

   async Task<Ownership?> ReadLockedAsync(CancellationToken cancellationToken) =>
      await _storage.LockAndReadRunnerAsync(cancellationToken).caf() is {} json ? JsonSerializer.Deserialize<Ownership>(json)._assert().NotNull() : null;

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

      internal Ownership Opened(Guid domainId, string? machineId, Guid generationId) => new(StoreId, domainId, generationId, $"{Environment.MachineName} ({Environment.UserName})", machineId);
      internal Ownership Closed() => new(StoreId, Domain, null, Location, Machine);
   }
}
