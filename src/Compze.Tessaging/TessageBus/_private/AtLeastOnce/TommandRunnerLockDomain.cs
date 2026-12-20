using Compze.Contracts;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Threading.Tasks;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The persistent machine-local folder in which every process that may run an endpoint's tommand runner takes its OS lock:<br/>
/// an <see cref="IProcessLockFamily"/> in its <c>locks</c> subfolder, with a runner lock for each endpoint and store, beside the domain's<br/>
/// id in <c>domain.id</c>, which the database's runner row records. By default <c>Compze/TommandRunners</c> in the account's local<br/>
/// application data folder: an endpoint names another with <see cref="ExactlyOnceEndpointBuilder.StoreTommandRunnerLocksIn"/>.</summary>
///<remarks>The family deletes a runner lock's files as the lock is released, and those a process left as it died, so the folder keeps no<br/>
/// file for every store an endpoint ever ran with. Takes of different runner locks never wait for each other.</remarks>
///<remarks>Earlier versions of Tessaging kept their own lock domain in the same folder, with other files, which only they touch:<br/>
/// <see cref="TommandRunnerLockDomainOfEarlierVersions"/>.</remarks>
sealed class TommandRunnerLockDomain(DirectoryInfo? folder = null)
{
   const string IdFileName = "domain.id";
   const string LocksFolderName = "locks";
   const string LockNameOfTheId = "lock domain id";

   readonly DirectoryInfo? _folder = folder;

   internal DirectoryInfo Directory()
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

   ///<summary>The lock domain that earlier versions of Tessaging kept in this domain's folder.</summary>
   internal TommandRunnerLockDomainOfEarlierVersions EarlierVersions() => new(Directory());

   internal static async Task<string?> MachineIdAsync(CancellationToken cancellationToken) =>
      OperatingSystem.IsWindows() ? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string
      : OperatingSystem.IsLinux() && File.Exists("/etc/machine-id") ? (await File.ReadAllTextAsync("/etc/machine-id", cancellationToken).caf()).Trim() : null;

   ///<summary>Returns the domain's id, which the domain gets the first time it is opened, under the domain's lock named<br/>
   /// <see cref="LockNameOfTheId"/>, so that two processes opening a new domain at once agree on its id.</summary>
   internal async Task<Guid> OpenAsync(CancellationToken cancellationToken)
   {
      var directory = Directory();
      using var lockOfTheId = await LocksIn(directory).LockNamed(LockNameOfTheId).TakeAsync("reading or creating the tommand runner lock domain's id", WaitTimeout.Infinite, cancellationToken).caf();
      return await ReadOrCreateIdAsync(directory, cancellationToken).caf();
   }

   ///<summary>Takes the runner lock <paramref name="name"/> for <paramref name="purpose"/> as soon as no other holder holds it.</summary>
   internal Task<IProcessLockHold> TakeRunnerLockAsync(string name, string purpose, CancellationToken cancellationToken) =>
      LocksIn(Directory()).LockNamed(name).TakeAsync(purpose, WaitTimeout.Infinite, cancellationToken);

   static IProcessLockFamily LocksIn(DirectoryInfo directory) => IProcessLockFamily.New(directory.CreateSubdirectory(LocksFolderName));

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
