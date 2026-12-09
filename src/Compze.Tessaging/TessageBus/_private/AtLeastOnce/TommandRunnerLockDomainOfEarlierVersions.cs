using Compze.Threading;
using Compze.Threading.Interprocess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The tommand runner lock domain that versions of Tessaging before 0.40.0-alpha kept, in the same folder as this version's: its id in<br/>
/// <c>lock-domain.id</c>, its lock <c>lock-domain.lock</c>, and a runner lock <c>{endpoint id}-{store id}.lock</c> for each endpoint and store.<br/>
/// The migration from those versions: this version takes over a generation that such a version left open as its process died, once its<br/>
/// runner lock, taken as those versions take it, proves no process of theirs runs the endpoint.</summary>
sealed class TommandRunnerLockDomainOfEarlierVersions
{
   //todo: Temporary, a migration from Tessaging 0.39 and earlier (Magnus, 2026-12-09, on topic 0bc908de8f97441fb8dc6e5dcde48732).
   //   Delete this class and its use in TommandRunnerOwnership in a later release, once no deployment runs an earlier version, and say
   //   in that release's changelog to upgrade through the release that has it.

   const string IdFileName = "lock-domain.id";
   const string DomainLockFileName = "lock-domain.lock";
   const string RunnerLockExtension = ".lock";

   readonly DirectoryInfo _directory;

   internal TommandRunnerLockDomainOfEarlierVersions(DirectoryInfo directory) => _directory = directory;

   ///<summary>The id of the earlier versions' domain, which their runner rows record: null where no earlier version ran.</summary>
   internal async Task<Guid?> IdAsync(CancellationToken cancellationToken)
   {
      var file = Path.Combine(_directory.FullName, IdFileName);
      return File.Exists(file) ? Guid.Parse(await File.ReadAllTextAsync(file, cancellationToken).caf()) : null;
   }

   ///<summary>The earlier versions' runner lock <paramref name="name"/>, taken at once for <paramref name="purpose"/> under their domain lock,<br/>
   /// as Tessaging 0.33.3 to 0.39 take it: or null if a process holds it, so that a process of an earlier version runs the endpoint.<br/>
   /// While this process holds it, no process of an earlier version can run the endpoint on this machine.</summary>
   internal async Task<IProcessLockHold?> TryTakeTheRunnerLockAsync(string name, string purpose, CancellationToken cancellationToken)
   {
      using var domainLock = await IProcessLock.New(new FileInfo(Path.Combine(_directory.FullName, DomainLockFileName)))
                                               .TakeAsync($"taking the tommand runner lock {name} of an earlier version of Tessaging", WaitTimeout.Infinite, cancellationToken).caf();
      return await IProcessLock.New(new FileInfo(Path.Combine(_directory.FullName, name + RunnerLockExtension))).TryTakeAsync(purpose, WaitTimeout.Zero, cancellationToken).caf();
   }
}
