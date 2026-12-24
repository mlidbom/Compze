using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Threading.Tasks;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The persistent machine-local folder in which every process that may run an endpoint's tommand runner takes its OS lock:<br/>
/// an <see cref="IProcessLockFamily"/> in its <c>locks</c> subfolder, with a runner lock for each endpoint and store, beside the domain's<br/>
/// id in <c>domain.id</c>, which the database's runner row records. By default <c>Compze/TommandRunners</c> in the account's local<br/>
/// application data folder: an endpoint names another with <see cref="ExactlyOnceEndpointBuilder.StoreTommandRunnerLocksIn"/>.</summary>
///<remarks>Releasing a runner lock removes its files. The lock family also removes files left by terminated processes.<br/>
/// Independent runner locks can be acquired concurrently. Earlier versions stored different files in this folder<br/>
/// (<see cref="LegacyTommandRunnerLockDomain"/>).</remarks>
sealed class TommandRunnerLockDomain(DirectoryInfo? folder = null)
{
   const string IdFileName = "domain.id";
   const string LocksFolderName = "locks";
   const string DomainIdLockName = "lock domain id";

   readonly DirectoryInfo? _folder = folder;

   internal DirectoryInfo GetOrCreateDirectory()
   {
      if(_folder is {} folder)
      {
         folder.Create();
         return folder;
      }
      var accountDirectory = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("LOCALAPPDATA") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
      State.Assert(accountDirectory != null && Path.IsPathFullyQualified(accountDirectory),
                   () => "The account running this endpoint needs a persistent local application data directory for its tommand runner.");
      return System.IO.Directory.CreateDirectory(Path.Combine(accountDirectory, "Compze", "TommandRunners"));
   }

   ///<summary>The lock domain that earlier versions of Tessaging stored in this domain's folder.</summary>
   internal LegacyTommandRunnerLockDomain GetLegacyDomain() => new(GetOrCreateDirectory());

   internal static async Task<string?> FindMachineIdAsync(CancellationToken cancellationToken) =>
      OperatingSystem.IsWindows() ? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string
      : OperatingSystem.IsLinux() && File.Exists("/etc/machine-id") ? (await File.ReadAllTextAsync("/etc/machine-id", cancellationToken).caf()).Trim() : null;

   ///<summary>Returns the domain's id, which the domain gets the first time it is opened, under the domain's lock named<br/>
   /// <see cref="DomainIdLockName"/>, so that two processes opening a new domain at once agree on its id.</summary>
   internal async Task<Guid> OpenAsync(CancellationToken cancellationToken)
   {
      var directory = GetOrCreateDirectory();
      using var domainIdLock = await CreateLockFamily(directory).CreateLock(DomainIdLockName).TakeAsync("reading or creating the tommand runner lock domain's id", WaitTimeout.Infinite, cancellationToken).caf();
      return await ReadOrCreateIdAsync(directory, cancellationToken).caf();
   }

   ///<summary>Takes the runner lock <paramref name="name"/> for <paramref name="purpose"/> as soon as no other holder holds it.</summary>
   internal Task<IProcessLockHold> TakeRunnerLockAsync(string name, string purpose, CancellationToken cancellationToken) =>
      CreateLockFamily(GetOrCreateDirectory()).CreateLock(name).TakeAsync(purpose, WaitTimeout.Infinite, cancellationToken);

   static IProcessLockFamily CreateLockFamily(DirectoryInfo directory) => IProcessLockFamily.New(directory.CreateSubdirectory(LocksFolderName));

   ///<summary>Called under the lock of the id.</summary>
   static async Task<Guid> ReadOrCreateIdAsync(DirectoryInfo directory, CancellationToken cancellationToken)
   {
      var file = Path.Combine(directory.FullName, IdFileName);
      if(File.Exists(file)) return Guid.Parse(await File.ReadAllTextAsync(file, cancellationToken).caf());
      var id = Guid.NewGuid();
      var temporary = Path.Combine(directory.FullName, $"{id:N}.tmp");
      await File.WriteAllTextAsync(temporary, id.ToString("D"), cancellationToken).caf();
      File.Move(temporary, file);
      return id;
   }
}
