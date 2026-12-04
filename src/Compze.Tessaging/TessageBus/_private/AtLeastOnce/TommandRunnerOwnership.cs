using System.Text.Json;
using Compze.Threading.ResourceAccess;
using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The right to run outside work for this endpoint and store. The machine-local lock covers the whole
/// lifetime of every delegate. The durable generation fences database transitions, including after a lost
/// database session. A generation closed after joining the delegates can be replaced on any machine.</summary>
sealed class TommandRunnerOwnership(ITessagingSqlLayer.IInboxSqlLayer storage, EndpointId endpointId)
{
   readonly ITessagingSqlLayer.IInboxSqlLayer _storage = storage;
   readonly EndpointId _endpointId = endpointId;
   readonly Guid _generation = Guid.NewGuid();
   IProcessLockHold? _hold;
   //A failed stop can leave a writer alive. Only a joined close or process death releases its OS hold.
   static readonly IThreadShared<HashSet<IProcessLockHold>> HeldByThisProcess = IThreadShared.New(new HashSet<IProcessLockHold>());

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

      var accountDirectory = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("LOCALAPPDATA") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
      State.Assert(accountDirectory != null && Path.IsPathFullyQualified(accountDirectory),
                   () => "The account running this endpoint needs a persistent local application data directory for its tommand runner.");
      var directory = Directory.CreateDirectory(Path.Combine(accountDirectory!, "Compze", "TommandRunners"));
      var domain = await ReadLockDomainAsync(directory, cancellationToken).caf();
      var machine = OperatingSystem.IsWindows()
         ? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string
         : OperatingSystem.IsLinux() && File.Exists("/etc/machine-id") ? (await File.ReadAllTextAsync("/etc/machine-id", cancellationToken).caf()).Trim() : null;
      var processLock = IProcessLock.New($"{_endpointId}-{initial.StoreId:N}", directory);
      var hold = await processLock.TakeAsync($"running at-least-once tommands of endpoint {_endpointId}", WaitTimeout.Infinite, cancellationToken).caf();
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
         _hold = hold;
         HeldByThisProcess.Locked(it => it.Add(hold));
      }
      catch
      {
         hold.Dispose();
         throw;
      }
   }

   ///<summary>Holds the runner row in the caller's short transaction until its attempt transition commits.</summary>
   internal async Task AssertCurrentInTransactionAsync(CancellationToken cancellationToken)
   {
      var owner = await ReadLockedAsync(cancellationToken).caf();
      State.Assert(owner?.Generation == _generation, () => $"This process no longer owns endpoint {_endpointId}'s tommand runner generation {_generation}.");
   }

   internal async Task CloseAfterJoiningAsync()
   {
      if(_hold == null) return;
      await TransactionScopeCe.ExecuteAsync(async () =>
      {
         var owner = (await ReadLockedAsync(CancellationToken.None).caf())._assert().NotNull();
         State.Assert(owner.Generation == _generation);
         await WriteAsync(owner.Closed(), false, CancellationToken.None).caf();
      }).caf();
      _hold.Dispose();
      HeldByThisProcess.Locked(it => it.Remove(_hold));
      _hold = null;
   }

   async Task<Ownership?> ReadLockedAsync(CancellationToken cancellationToken) =>
      await _storage.LockAndReadRunnerAsync(cancellationToken).caf() is {} json ? JsonSerializer.Deserialize<Ownership>(json)._assert().NotNull() : null;

   Task WriteAsync(Ownership owner, bool creating, CancellationToken cancellationToken) =>
      _storage.WriteRunnerAsync(JsonSerializer.Serialize(owner), creating, cancellationToken);

   static async Task<Guid> ReadLockDomainAsync(DirectoryInfo directory, CancellationToken cancellationToken)
   {
      using var hold = await IProcessLock.New("lock-domain", directory).TakeAsync("initializing the tommand runner lock domain", WaitTimeout.Infinite, cancellationToken).caf();
      var file = Path.Combine(directory.FullName, "lock-domain.id");
      if(File.Exists(file)) return Guid.Parse(await File.ReadAllTextAsync(file, cancellationToken).caf());
      var id = Guid.NewGuid();
      var temporary = Path.Combine(directory.FullName, $"{id:N}.tmp");
      await File.WriteAllTextAsync(temporary, id.ToString("D"), cancellationToken).caf();
      File.Move(temporary, file);
      return id;
   }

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
