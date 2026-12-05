using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The persistent machine-local directory in which all processes recovering this worker take its OS lock.
/// Testing hosts use their test-data directory so throwaway database identities leave no lock files in a deployer's account.</summary>
sealed class TommandRunnerLockDomain(DirectoryInfo? testingDirectory = null)
{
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
      return System.IO.Directory.CreateDirectory(Path.Combine(accountDirectory!, "Compze", "TommandRunners"));
   }

   internal static async Task<string?> MachineIdAsync(CancellationToken cancellationToken) =>
      OperatingSystem.IsWindows() ? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string
      : OperatingSystem.IsLinux() && File.Exists("/etc/machine-id") ? (await File.ReadAllTextAsync("/etc/machine-id", cancellationToken).caf()).Trim() : null;

   internal static async Task<Guid> ReadIdAsync(DirectoryInfo directory, CancellationToken cancellationToken)
   {
      using var hold = await IProcessLock.New(new FileInfo(Path.Combine(directory.FullName, "lock-domain.lock"))).TakeAsync("initializing the tommand runner lock domain", WaitTimeout.Infinite, cancellationToken).caf();
      var file = Path.Combine(directory.FullName, "lock-domain.id");
      if(File.Exists(file)) return Guid.Parse(await File.ReadAllTextAsync(file, cancellationToken).caf());
      var id = Guid.NewGuid();
      var temporary = Path.Combine(directory.FullName, $"{id:N}.tmp");
      await File.WriteAllTextAsync(temporary, id.ToString("D"), cancellationToken).caf();
      File.Move(temporary, file);
      return id;
   }

}
