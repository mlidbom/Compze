using Compze.DbPool;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Text;
using Compze.Contracts;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Processes;
using Microsoft.Diagnostics.NETCore.Client;
using NCrunch.Framework;
using Compze.Tests.SameMachine.EndpointHostProcess;
//The unqualified name Program silently resolves to the entry point xUnit v3 generates into THIS test assembly, not to the endpoint host process's class.
using EndpointHostProcessProgram = Compze.Tests.SameMachine.EndpointHostProcess.Program;

namespace Compze.Tests.Integration.SameMachine;

///<summary>The specification-side handle to the separate OS process hosting an endpoint over the specification's transport<br/>
/// (<see cref="EndpointHostProcessProgram"/>): launches it with the Tessaging composition the specification chooses, captures its<br/>
/// console output as it is written — the process has no test runner to speak through, so a failure inside it is otherwise<br/>
/// invisible: it just never announces itself, and the conversation fails as though no handler existed — and kills it on dispose.</summary>
sealed class EndpointHostProcessHandle : IAsyncDisposable
{
   readonly Process _process;
   readonly CapturedConsoleStream _standardOutput = new();
   readonly CapturedConsoleStream _standardError = new();
   readonly TaskCompletionSource _outsideWorkerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<string> _registryServerStoppedOnAFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _acceptingForbidden = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _metTheSpecificationsEndpoint = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _testingHostMade = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<string> _endpointStartedAt = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<string> _endpointStoppedOnAFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly ConcurrentDictionary<int, TaskCompletionSource> _published = [];
   readonly Task _consoleCaptured;

   ///<summary>Launches the endpoint host process hosting <paramref name="composition"/> (one of <see cref="EndpointHostProcessProgram"/>'s<br/>
   /// composition arguments), participating in the interprocess registry named <paramref name="registryName"/> whose backing file<br/>
   /// lives in <paramref name="workDirectory"/>. It speaks the transport this specification runs on. An exactly-once composition keeps its<br/>
   /// endpoint's tables in the database of this specification's sql layer that <paramref name="sharedDatabase"/> shares, which the process's<br/>
   /// own pool joins, its connections opened with the driver's <paramref name="connectionSettings"/>, as a connection string writes them, if any.</summary>
   internal static EndpointHostProcessHandle Start(string registryName, DirectoryInfo workDirectory, string composition, DirectoryInfo? accountDirectory = null, SharedReservation? sharedDatabase = null, string? connectionSettings = null) =>
      new($"{registryName} \"{workDirectory.FullName}\" {Environment.ProcessId} {composition} {TestEnv.Transport}", accountDirectory: accountDirectory, sharedDatabase: sharedDatabase, connectionSettings: connectionSettings);

   ///<summary>Launches the endpoint host process hosting a registry server of the registry across machines<br/>
   /// (<see cref="EndpointHostProcessProgram.RegistryServerMode"/>), which writes the address it listens at to a file in<br/>
   /// <paramref name="workDirectory"/>: see <see cref="RegistryServerAddressOnceWritten"/>. With <paramref name="canBeForbiddenToAccept"/>,<br/>
   /// on Linux, the process forbids itself to accept connections when asked: see <see cref="ForbidItsRegistryServerToAcceptAsync"/>.</summary>
   internal static EndpointHostProcessHandle StartHostingARegistryServer(DirectoryInfo workDirectory, bool canBeForbiddenToAccept = false) =>
      new($"{EndpointHostProcessProgram.RegistryServerMode} \"{workDirectory.FullName}\" {Environment.ProcessId}{(canBeForbiddenToAccept ? $" {EndpointHostProcessProgram.CanBeForbiddenToAccept}" : "")}",
          workDirectory);

   ///<summary>Launches the endpoint host process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing<br/>
   /// (<see cref="EndpointHostProcessProgram.TestProcessWithATestingHostMode"/>), with <paramref name="temporaryFolder"/> as its temp folder:<br/>
   /// see <see cref="AwaitItsTestingHostMadeAsync"/> and <see cref="EndItAsATestProcessEndsAsync"/>. It is started as a test runner starts a<br/>
   /// test process, with no <see cref="TestProcessDirectory.Variable"/> to inherit, unless <paramref name="directoryOfTheTestProcessThatStartsIt"/><br/>
   /// gives the directory of the test process it is started by.</summary>
   internal static EndpointHostProcessHandle StartStandingInForATestProcessWithATestingHost(DirectoryInfo temporaryFolder, bool leavingTheHostUndisposed,
                                                                                         DirectoryInfo? directoryOfTheTestProcessThatStartsIt = null) =>
      new($"{EndpointHostProcessProgram.TestProcessWithATestingHostMode}{(leavingTheHostUndisposed ? $" {EndpointHostProcessProgram.LeavingTheTestingHostUndisposed}" : "")}",
          environmentVariables: new Dictionary<string, string?>
                                {
                                   ["TEMP"] = temporaryFolder.FullName,
                                   ["TMP"] = temporaryFolder.FullName,
                                   ["TMPDIR"] = temporaryFolder.FullName,
                                   [TestProcessDirectory.Variable] = directoryOfTheTestProcessThatStartsIt?.FullName
                                });

   ///<summary>Launches the endpoint host process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing whose<br/>
   /// testing host runs an exactly-once endpoint with a tommand runner, in an environment of the test's own that binds the endpoint's<br/>
   /// database (<see cref="EndpointHostProcessProgram.HostingAnEndpointThatBindsItsOwnDatabase"/>): the one <paramref name="sharedDatabase"/><br/>
   /// shares. Its temp folder is <paramref name="temporaryFolder"/>, and the folder of the account running it, where the account's<br/>
   /// production endpoints keep their files, is <paramref name="accountFolder"/>. See <see cref="AddressOfItsStartedEndpointAsync"/> and<br/>
   /// <see cref="EndItAsATestProcessEndsAsync"/>.</summary>
   internal static EndpointHostProcessHandle StartStandingInForATestProcessHostingAnEndpointThatBindsItsOwnDatabase(DirectoryInfo temporaryFolder, DirectoryInfo accountFolder,
                                                                                                                   SharedReservation sharedDatabase) =>
      new($"{EndpointHostProcessProgram.TestProcessWithATestingHostMode} {EndpointHostProcessProgram.HostingAnEndpointThatBindsItsOwnDatabase}",
          accountDirectory: accountFolder,
          sharedDatabase: sharedDatabase,
          environmentVariables: new Dictionary<string, string?>
                                {
                                   ["TEMP"] = temporaryFolder.FullName,
                                   ["TMP"] = temporaryFolder.FullName,
                                   ["TMPDIR"] = temporaryFolder.FullName,
                                   [TestProcessDirectory.Variable] = null
                                });

   ///<summary>Where the registry server writes its address, for a process that hosts one.</summary>
   readonly DirectoryInfo? _registryServerWritesItsAddressIn;

   ///<param name="arguments">The process's command line arguments, after the path of its dll.</param>
   ///<param name="registryServerWritesItsAddressIn">Where a process that hosts a registry server writes its address, if it hosts one.</param>
   ///<param name="accountDirectory">The local application data folder of the account running the process, if not this process's.</param>
   ///<param name="sharedDatabase">The database this specification's pool shares with the process, if any: see <see cref="EndpointHostProcessProgram.SharedReservationVariable"/>.</param>
   ///<param name="connectionSettings">The driver's settings for the process's connections to <paramref name="sharedDatabase"/>, if any.</param>
   ///<param name="environmentVariables">Environment variables the process gets other values of than this process's: none where the value is null.</param>
   EndpointHostProcessHandle(string arguments, DirectoryInfo? registryServerWritesItsAddressIn = null, DirectoryInfo? accountDirectory = null, SharedReservation? sharedDatabase = null, string? connectionSettings = null,
                             IReadOnlyDictionary<string, string?>? environmentVariables = null)
   {
      _registryServerWritesItsAddressIn = registryServerWritesItsAddressIn;
      var startInfo = new ProcessStartInfo("dotnet", $"\"{EndpointHostProcessDll()}\" {arguments}")
                      {
                         UseShellExecute = false,
                         CreateNoWindow = true,
                         RedirectStandardInput = true,
                         RedirectStandardOutput = true,
                         RedirectStandardError = true
                      };
      if(sharedDatabase != null)
      {
         startInfo.Environment[EndpointHostProcessProgram.SharedReservationVariable] = sharedDatabase.ToString();
         startInfo.Environment[EndpointHostProcessProgram.SharedReservationSqlLayerVariable] = TestEnv.SqlLayer.ToString();
         if(connectionSettings != null) startInfo.Environment[EndpointHostProcessProgram.ConnectionSettingsVariable] = connectionSettings;
      }
      if(accountDirectory != null)
      {
         accountDirectory.Create();
         startInfo.Environment[OperatingSystem.IsWindows() ? "LOCALAPPDATA" : "XDG_DATA_HOME"] = accountDirectory.FullName;
      }
      //Under NCrunch the endpoint host process's dependencies are coverage-instrumented and call into NCrunch runtime assemblies that
      //live in this test process's base directory but not in the endpoint host process's dependency closure. The endpoint host process
      //resolves them from the directory this variable names - see Program.MakeNCrunchInstrumentedDependenciesLoadable in its project.
      if(NCrunchEnvironment.NCrunchIsResident()) startInfo.Environment[EndpointHostProcessProgram.NCrunchRuntimeAssemblyDirectoryVariableName] = AppContext.BaseDirectory;
      foreach(var (name, value) in environmentVariables ?? new Dictionary<string, string?>())
      {
         if(value is null) startInfo.Environment.Remove(name);
         else startInfo.Environment[name] = value;
      }
      _process = ChildServiceProcess.Start(startInfo);
      _consoleCaptured = Task.WhenAll(
         ChildProcessConsole.ReadOnDedicatedThreadAsync(_process.StandardOutput, "The endpoint host process's standard output", line =>
         {
            _standardOutput.Append(line);
            if(line == EndpointHostProcessProgram.OutsideWorkerStarted) _outsideWorkerStarted.TrySetResult();
            if(line == EndpointHostProcessProgram.AcceptingForbidden) _acceptingForbidden.TrySetResult();
            if(line == EndpointHostProcessProgram.MetTheSpecificationsEndpoint) _metTheSpecificationsEndpoint.TrySetResult();
            if(line == EndpointHostProcessProgram.TestingHostMade) _testingHostMade.TrySetResult();
            if(line.StartsWith(EndpointHostProcessProgram.Published, StringComparison.Ordinal))
               PublicationOf(int.Parse(line[EndpointHostProcessProgram.Published.Length..], CultureInfo.InvariantCulture)).TrySetResult();
            if(line.StartsWith(EndpointHostProcessProgram.RegistryServerStoppedOnAFailure, StringComparison.Ordinal))
               _registryServerStoppedOnAFailure.TrySetResult(line[EndpointHostProcessProgram.RegistryServerStoppedOnAFailure.Length..]);
            if(line.StartsWith(EndpointHostProcessProgram.EndpointStartedAt, StringComparison.Ordinal))
               _endpointStartedAt.TrySetResult(line[EndpointHostProcessProgram.EndpointStartedAt.Length..]);
            if(line.StartsWith(EndpointHostProcessProgram.EndpointStoppedOnAFailure, StringComparison.Ordinal))
               _endpointStoppedOnAFailure.TrySetResult(line[EndpointHostProcessProgram.EndpointStoppedOnAFailure.Length..]);
         }),
         ChildProcessConsole.ReadOnDedicatedThreadAsync(_process.StandardError, "The endpoint host process's standard error", _standardError.Append));
   }

   ///<summary>Every conversation failure should first call this: when the endpoint host process died, the conversation fails as<br/>
   /// though no handler existed, and only the process's exit code and console output tell the real story.</summary>
   internal void ThrowDescribingTheFailureIfTheProcessHasExited()
   {
      if(!_process.HasExited) return;
      //refactor: Synchronous callers can observe exit before the last console lines arrive. Await _consoleCaptured
      //   when converting those callers to async, or have them use AwaitWhileItRunsAsync. WaitForExitAsync and
      //   AwaitWhileItRunsAsync already do so.
      throw new InvalidOperationException($"The endpoint host process exited prematurely with exit code {_process.ExitCode}.{Environment.NewLine}{ConsoleOutput}");
   }

   static readonly TimeSpan PatienceWithStartup = TimeSpan.FromSeconds(60);
   static readonly TimeSpan PauseBetweenLooksForTheAddress = TimeSpan.FromMilliseconds(50);

   ///<summary>The address the registry server hosted by a process that <see cref="StartHostingARegistryServer"/> launched listens<br/>
   /// at, once it has written it.</summary>
   internal IPEndPoint RegistryServerAddressOnceWritten()
   {
      var addressFile = new FileInfo(Path.Combine(_registryServerWritesItsAddressIn._assert().NotNull().FullName, EndpointHostProcessProgram.RegistryServerAddressFileName));
      var deadline = DateTime.UtcNow + PatienceWithStartup;
      string? address;
      while(!File.Exists(addressFile.FullName) || (address = TryReadWhileAnotherProcessMayHoldIt(addressFile)) == null)
      {
         ThrowDescribingTheFailureIfTheProcessHasExited();
         if(DateTime.UtcNow > deadline) throw new TimeoutException($"The endpoint host process wrote no registry server address that could be read within {PatienceWithStartup}.{Environment.NewLine}{ConsoleOutput}");
         Thread.Sleep(PauseBetweenLooksForTheAddress);
      }
      return IPEndPoint.Parse(address);
   }

   ///<summary>Reads <paramref name="file"/>, sharing it with whatever else holds it, or answers null if a process holds it in a way<br/>
   /// that refuses even that: something on a Windows runner of CI run 49218428951 held the address file, just renamed into<br/>
   /// place, for a moment, failing the read with "being used by another process".</summary>
   static string? TryReadWhileAnotherProcessMayHoldIt(FileInfo file)
   {
      try
      {
         using var reader = new StreamReader(new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
         return reader.ReadToEnd();
      }
      //A sharing violation only: the endpoint host process closes the file before renaming it into place, so whoever holds it
      //is another process, which lets go of it.
      catch(IOException sharingViolation) when(sharingViolation.HResult == SharingViolation)
      {
         return null;
      }
   }

   ///<summary>The <see cref="Exception.HResult"/> of the <see cref="IOException"/> Windows answers an open of a file that another<br/>
   /// process holds in a way that refuses it with: ERROR_SHARING_VIOLATION.</summary>
   const int SharingViolation = unchecked((int)0x80070020);

   ///<summary>Has a process that <see cref="StartHostingARegistryServer"/> launched able to be forbidden to accept forbid itself to<br/>
   /// accept connections, and returns once it has: from then on, its registry server's every attempt to accept a connection fails.</summary>
   internal async Task ForbidItsRegistryServerToAcceptAsync(CancellationToken patience)
   {
      await _process.StandardInput.WriteLineAsync(EndpointHostProcessProgram.ForbidAccepting);
      await AwaitWhileItRunsAsync(_acceptingForbidden.Task.WaitAsync(patience), "forbid itself to accept connections", patience);
   }

   ///<summary>The full name of the type of what the registry server's <see cref="Compze.Hosting.AcrossMachines.EndpointRegistryServer.Stopped"/> task<br/>
   /// failed with, once the process hosting it, which <see cref="StartHostingARegistryServer"/> launched, has said that the server<br/>
   /// stopped on a failure.</summary>
   internal async Task<string> TypeOfWhatStoppedTheRegistryServerAsync(CancellationToken patience)
   {
      await AwaitWhileItRunsAsync(_registryServerStoppedOnAFailure.Task.WaitAsync(patience), "say that its registry server stopped on a failure", patience);
      return await _registryServerStoppedOnAFailure.Task;
   }

   ///<summary>The id of the endpoint host process.</summary>
   internal int ProcessId => _process.Id;

   ///<summary>The address the process's endpoint listens at, once the endpoint has started.</summary>
   internal async Task<string> AddressOfItsStartedEndpointAsync(CancellationToken patience)
   {
      await AwaitWhileItRunsAsync(_endpointStartedAt.Task.WaitAsync(patience), "start its endpoint", patience);
      return await _endpointStartedAt.Task;
   }

   ///<summary>The messages of what the process's endpoint stopped on, on one line, once the process has said that its endpoint<br/>
   /// stopped on a failure.</summary>
   internal async Task<string> WhatItsEndpointStoppedOnAsync(CancellationToken patience)
   {
      await AwaitWhileItRunsAsync(_endpointStoppedOnAFailure.Task.WaitAsync(patience), "say that its endpoint stopped on a failure", patience);
      return await _endpointStoppedOnAFailure.Task;
   }

   ///<summary>Waits for the exactly-once child to reach its announcement, or reports its exit or startup timeout with its console output.</summary>
   internal async Task AwaitReadyToAnnounceAsync(NamedPipeServerStream permission)
   {
      using var patience = new CancellationTokenSource(PatienceWithStartup);
      await AwaitWhileItRunsAsync(permission.WaitForConnectionAsync(patience.Token), "reach address announcement", patience.Token);
   }

   ///<summary>Awaits <paramref name="whatOnlyThisProcessCauses"/>, such as its connection to a pipe the specification serves, failing<br/>
   /// with this process's story when it can't come: if the process exits first, its exit code and console output; if<br/>
   /// <paramref name="patience"/> runs out first, its console output and a dump of the still-running process, which shows what each of<br/>
   /// its threads was doing instead. <paramref name="whatItIsToDo"/> completes the sentence "The endpoint host process did not …".</summary>
   internal async Task AwaitWhileItRunsAsync(Task whatOnlyThisProcessCauses, string whatItIsToDo, CancellationToken patience)
   {
      var exited = _process.WaitForExitAsync(patience);
      await Task.WhenAny(whatOnlyThisProcessCauses, exited);
      if(whatOnlyThisProcessCauses.IsCompletedSuccessfully) return;

      if(_process.HasExited)
      {
         await _consoleCaptured;
         throw new InvalidOperationException($"The endpoint host process did not {whatItIsToDo}: it exited first, with exit code {_process.ExitCode}.{Environment.NewLine}{ConsoleOutput}");
      }

      if(patience.IsCancellationRequested)
         throw new TimeoutException($"The endpoint host process did not {whatItIsToDo} in time, and is still running. {DumpOfTheStillRunningProcess(whatItIsToDo)}{Environment.NewLine}{ConsoleOutput}");

      await whatOnlyThisProcessCauses;
   }

   ///<summary>Where the dump of this process is: or, when the process's diagnostics server couldn't write it, such as when the process<br/>
   /// exited meanwhile, why not. A failure to dump must not hide the failure the dump was to explain.</summary>
   string DumpOfTheStillRunningProcess(string whatItWasToDo)
   {
      try
      {
         return $"Its dump is at {TestProcessDump.WriteProcessDump(_process.Id, $"Endpoint host process did not {whatItWasToDo}").FullName}.";
      }
      catch(DiagnosticsClientException dumpFailure)
      {
         return $"Its dump could not be written: {dumpFailure}";
      }
   }

   internal string ConsoleOutput => $"""
      --- endpoint host process standard output ---
      {_standardOutput}
      --- endpoint host process standard error ---
      {_standardError}
      """;

   internal async Task<int> WaitForExitAsync(CancellationToken cancellationToken)
   {
      await _process.WaitForExitAsync(cancellationToken);
      await _consoleCaptured.WaitAsync(cancellationToken);
      return _process.ExitCode;
   }

   internal Task AwaitOutsideWorkerStartupAsync(CancellationToken cancellationToken) =>
      AwaitWhileItRunsAsync(_outsideWorkerStarted.Task.WaitAsync(cancellationToken), "start its outside worker", cancellationToken);

   ///<summary>Waits until a process hosting a <see cref="EndpointHostProcessProgram.BestEffortPublisherComposition"/> has met the<br/>
   /// specification's endpoint.</summary>
   internal Task AwaitMeetingTheSpecificationsEndpointAsync(CancellationToken patience) =>
      AwaitWhileItRunsAsync(_metTheSpecificationsEndpoint.Task.WaitAsync(patience), "meet the specification's endpoint", patience);

   ///<summary>Has a process hosting a <see cref="EndpointHostProcessProgram.BestEffortPublisherComposition"/> publish the tevent numbered<br/>
   /// <paramref name="number"/>, and waits until the publish has committed.</summary>
   internal async Task PublishAsync(int number, CancellationToken patience)
   {
      await _process.StandardInput.WriteLineAsync(EndpointHostProcessProgram.Publish + number.ToString(CultureInfo.InvariantCulture));
      await AwaitWhileItRunsAsync(PublicationOf(number).Task.WaitAsync(patience), $"publish tevent {number}", patience);
   }

   TaskCompletionSource PublicationOf(int number) => _published.GetOrAdd(number, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

   ///<summary>Waits until a process that <see cref="StartStandingInForATestProcessWithATestingHost"/> launched has made its testing host.</summary>
   internal Task AwaitItsTestingHostMadeAsync(CancellationToken patience) =>
      AwaitWhileItRunsAsync(_testingHostMade.Task.WaitAsync(patience), "make its testing host", patience);

   ///<summary>Ends a process that <see cref="StartStandingInForATestProcessWithATestingHost"/> launched as a test process ends once its tests<br/>
   /// have run, by ending its standard input, and returns its exit code once it has exited.</summary>
   internal async Task<int> EndItAsATestProcessEndsAsync(CancellationToken patience)
   {
      _process.StandardInput.Close();
      return await WaitForExitAsync(patience);
   }

   ///<summary>Has a process hosting a <see cref="EndpointHostProcessProgram.StoppedWhenToldComposition"/> hand its endpoint over to a successor<br/>
   /// that announces it within <paramref name="successorAnnouncesWithin"/>, and returns once the process has exited, as it does once it has<br/>
   /// handed over.</summary>
   internal Task HandItsEndpointOverToASuccessorAsync(TimeSpan successorAnnouncesWithin, CancellationToken patience) =>
      StopItsEndpointAsTheLineSaysAsync(EndpointHostProcessProgram.HandOverToASuccessorWithin + ((int)successorAnnouncesWithin.TotalMilliseconds).ToString(CultureInfo.InvariantCulture), patience);

   ///<summary>Has a process hosting a <see cref="EndpointHostProcessProgram.StoppedWhenToldComposition"/> stop its endpoint with no successor,<br/>
   /// and returns once the process has exited, as it does once its endpoint has stopped.</summary>
   internal Task StopItsEndpointWithoutASuccessorAsync(CancellationToken patience) =>
      StopItsEndpointAsTheLineSaysAsync(EndpointHostProcessProgram.StopWithoutASuccessor, patience);

   async Task StopItsEndpointAsTheLineSaysAsync(string line, CancellationToken patience)
   {
      await _process.StandardInput.WriteLineAsync(line);
      var exitCode = await WaitForExitAsync(patience);
      if(exitCode != 0) throw new InvalidOperationException($"The endpoint host process failed to stop its endpoint as told by '{line}': it exited with exit code {exitCode}.{Environment.NewLine}{ConsoleOutput}");
   }

   ///<summary>What the process has written to its standard error.</summary>
   internal string StandardError => _standardError.ToString();

   internal Task RequestOutsideWorkStopAsync() => _process.StandardInput.WriteLineAsync("begin-stop");

   internal async Task StopOutsideWorkCleanlyAsync(CancellationToken cancellationToken)
   {
      await _process.StandardInput.WriteLineAsync("stop");
      if(await WaitForExitAsync(cancellationToken) != 0) throw new InvalidOperationException(ConsoleOutput);
   }

   public async ValueTask DisposeAsync()
   {
      if(!_process.HasExited) _process.Kill(entireProcessTree: true);
      await _process.WaitForExitAsync();
      await _consoleCaptured;
      _process.Dispose();
   }

   ///<summary>Locates <c>Compze.Tests.SameMachine.EndpointHostProcess.dll</c> in that project's OWN build output — launched from this test<br/>
   /// project's output its deps.json demands assembly versions this project's output does not carry.<br/>
   /// In a normal build the projects share one output tree, so the sibling output directory is this one with the project name swapped, which<br/>
   /// stays correct across configurations and target frameworks. Under NCrunch every project builds into its own isolated workspace — no<br/>
   /// sibling exists — but the endpoint host assembly is loaded into this process from that workspace's output, which the settings in its<br/>
   /// <c>.v3.ncrunchproject</c> file make runnable, so the loaded assembly's location is the dll to launch.</summary>
   static string EndpointHostProcessDll()
   {
      if(NCrunchEnvironment.NCrunchIsResident())
      {
         var workspaceDll = typeof(TommandSentToTheEndpointHostProcess).Assembly.Location;
         var dependenciesAreMaterializedAlongsideIt = File.Exists(Path.Combine(Path.GetDirectoryName(workspaceDll)._assert().NotNull(), "Compze.Tessaging.dll"));
         return dependenciesAreMaterializedAlongsideIt
                   ? workspaceDll
                   : throw new FileNotFoundException($"The endpoint host process's NCrunch workspace output '{workspaceDll}' is missing its dependencies, so it cannot run standalone. Its .v3.ncrunchproject file must set CopyReferencedAssembliesToWorkspace to True.");
      }

      var siblingOutputDll = Path.Combine(AppContext.BaseDirectory.Replace("Compze.Tests.Integration", "Compze.Tests.SameMachine.EndpointHostProcess", StringComparison.Ordinal),
                                          "Compze.Tests.SameMachine.EndpointHostProcess.dll");
      return File.Exists(siblingOutputDll)
                ? siblingOutputDll
                : throw new FileNotFoundException($"The endpoint host process build output was not found at '{siblingOutputDll}'. Building the solution produces it.");
   }

   ///<summary>One console stream of the endpoint host process, captured as it is written so that a failure can report what the process said.</summary>
   class CapturedConsoleStream
   {
      readonly StringBuilder _capturedText = new();

      internal void Append(string line)
      {
         lock(_capturedText) _capturedText.AppendLine(line);
      }

      public override string ToString()
      {
         lock(_capturedText) return _capturedText.ToString();
      }
   }
}
