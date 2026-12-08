using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Threading;
using Compze.Threading.Interprocess;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The persistent machine-local directory in which all processes recovering this worker take its OS lock: a<br/>
/// <see cref="RunnerLock"/> for each endpoint and store, beside the domain's own lock and its id.<br/>
/// Testing hosts use their test-data directory so throwaway database identities leave no lock files in a deployer's account.</summary>
///<remarks>A process's first open of the domain deletes the files of every runner lock that no one holds: those of the endpoints that<br/>
/// stopped, and of those whose process died. Otherwise a file is left for every store an endpoint ever ran with, and creating a file in<br/>
/// a folder of millions takes a tenth of a second.</remarks>
///<remarks>Deleting a lock file while another process opens it could let two processes hold it at once: one holding the deleted file,<br/>
/// and one holding the file created anew at its path. So the domain's own lock, whose file is never deleted, serializes them: a runner<br/>
/// lock is taken only under it, and its files deleted only under it, once no one holds the lock. Releasing a runner lock needs no<br/>
/// domain lock, so an endpoint's stop never waits for other endpoints' starts.</remarks>
sealed partial class TommandRunnerLockDomain(DirectoryInfo? testingDirectory = null)
{
   internal const string DomainLockFileName = "lock-domain.lock";
   const string RunnerLockExtension = ".lock";
   static readonly TimeSpan PauseBeforeTryingAgain = TimeSpan.FromMilliseconds(50);
   ///<summary>The folders of the domains this process has opened, and so has deleted the unheld runner locks of: each only at its first open,<br/>
   /// so that a start holds the domain lock only briefly, however many endpoints run.</summary>
   static readonly IThreadShared<HashSet<string>> SweptByThisProcess = IThreadShared.New(new HashSet<string>(StringComparer.Ordinal));
   readonly DirectoryInfo? _testingDirectory = testingDirectory;

   internal DirectoryInfo Directory()
   {
      if(_testingDirectory is {} testDirectory)
      {
         testDirectory.Create();
         return testDirectory;
      }
      var accountDirectory = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("LOCALAPPDATA") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
      State.Assert(accountDirectory != null && Path.IsPathFullyQualified(accountDirectory),
                   () => "The account running this endpoint needs a persistent local application data directory for its tommand runner.");
      return System.IO.Directory.CreateDirectory(Path.Combine(accountDirectory, "Compze", "TommandRunners"));
   }

   internal static async Task<string?> MachineIdAsync(CancellationToken cancellationToken) =>
      OperatingSystem.IsWindows() ? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string
      : OperatingSystem.IsLinux() && File.Exists("/etc/machine-id") ? (await File.ReadAllTextAsync("/etc/machine-id", cancellationToken).caf()).Trim() : null;

   ///<summary>Returns the domain's id, which the domain gets the first time it is opened. This process's first open of the domain also<br/>
   /// deletes the files of every <see cref="RunnerLock"/> that no one holds: those left behind by endpoints that are gone.</summary>
   internal async Task<Guid> OpenAsync(CancellationToken cancellationToken)
   {
      var directory = Directory();
      using var domainLock = await TakeTheDomainLockAsync(directory, "opening the tommand runner lock domain", cancellationToken).caf();
      if(!SweptByThisProcess.Locked(it => it.Contains(directory.FullName))) DeleteTheRunnerLocksNoOneHolds(directory);
      return await ReadOrCreateIdAsync(directory, cancellationToken).caf();
   }

   ///<summary>Takes the <see cref="RunnerLock"/> <paramref name="name"/> for <paramref name="purpose"/> as soon as no other holder holds it.</summary>
   internal async Task<RunnerLock> TakeRunnerLockAsync(string name, string purpose, CancellationToken cancellationToken)
   {
      var directory = Directory();
      var runnerLock = new RunnerLock(new FileInfo(Path.Combine(directory.FullName, name + RunnerLockExtension)));
      while(true)
      {
         using(await TakeTheDomainLockAsync(directory, $"taking the tommand runner lock {name}", cancellationToken).caf())
         {
            if(runnerLock.TryTake(purpose, cancellationToken)) return runnerLock;
         }
         await Task.Delay(PauseBeforeTryingAgain, cancellationToken).caf();
      }
   }

   ///<summary>Called under the domain lock, so this process's opens of the domain sweep it once, one at a time.</summary>
   static void DeleteTheRunnerLocksNoOneHolds(DirectoryInfo directory)
   {
      foreach(var runnerLock in RunnerLocksIn(directory)) runnerLock.DeleteUnlessHeld();
      SweptByThisProcess.Locked(it => it.Add(directory.FullName));
   }

   static IReadOnlyList<RunnerLock> RunnerLocksIn(DirectoryInfo directory) =>
   [
      ..directory.EnumerateFiles()
                 .Where(file => file.Name.EndsWith(RunnerLockExtension, StringComparison.Ordinal) && file.Name != DomainLockFileName)
                 .Select(file => new RunnerLock(file))
   ];

   static Task<IProcessLockHold> TakeTheDomainLockAsync(DirectoryInfo directory, string purpose, CancellationToken cancellationToken) =>
      IProcessLock.New(new FileInfo(Path.Combine(directory.FullName, DomainLockFileName))).TakeAsync(purpose, WaitTimeout.Infinite, cancellationToken);

   ///<summary>Called under the domain lock.</summary>
   static async Task<Guid> ReadOrCreateIdAsync(DirectoryInfo directory, CancellationToken cancellationToken)
   {
      var file = Path.Combine(directory.FullName, "lock-domain.id");
      if(File.Exists(file)) return Guid.Parse(await File.ReadAllTextAsync(file, cancellationToken).caf());
      var id = Guid.NewGuid();
      var temporary = Path.Combine(directory.FullName, $"{id:N}.tmp");
      await File.WriteAllTextAsync(temporary, id.ToString("D"), cancellationToken).caf();
      File.Move(temporary, file);
      return id;
   }
}
