using Compze.DbPool;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Text;
using Compze.Internals.Contracts;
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

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

///<summary>The specification-side handle to the separate OS process hosting an endpoint over the specification's transport<br/>
/// (<see cref="EndpointHostProcessProgram"/>): starts it with the Tessaging composition the specification chooses, captures its<br/>
/// console output as it is written — the process has no test runner to speak through, so a failure inside it is otherwise<br/>
/// invisible: it just never announces itself, and the conversation fails as though no handler existed — and kills it on dispose.</summary>
sealed class EndpointHostProcessHandle : IAsyncDisposable
{
   readonly Process _process;
   readonly CapturedConsoleStream _standardOutput = new();
   readonly CapturedConsoleStream _standardError = new();
   readonly TaskCompletionSource _outsideWorkerStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<string> _registryServerFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _acceptingForbidden = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _specificationEndpointDiscovered = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _testingHostCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<string> _endpointStartedAt = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<string> _endpointFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly ConcurrentDictionary<int, TaskCompletionSource> _published = [];
   readonly Task _consoleCaptured;

   ///<summary>Starts the endpoint host process hosting <paramref name="composition"/> (one of <see cref="EndpointHostProcessProgram"/>'s<br/>
   /// composition arguments), participating in the interprocess registry named <paramref name="registryName"/> whose backing file<br/>
   /// lives in <paramref name="workDirectory"/>. It speaks the transport this specification runs on. An exactly-once composition stores its<br/>
   /// endpoint's tables in the database of this specification's sql layer that <paramref name="sharedDatabase"/> shares, which the process's<br/>
   /// own pool joins, its connections opened with the driver's <paramref name="connectionSettings"/>, as a connection string writes them, if any.</summary>
   internal static EndpointHostProcessHandle Start(string registryName, DirectoryInfo workDirectory, string composition, DirectoryInfo? accountDirectory = null, SharedReservation? sharedDatabase = null, string? connectionSettings = null) =>
      new($"{registryName} \"{workDirectory.FullName}\" {Environment.ProcessId} {composition} {TestEnv.Transport}", accountDirectory: accountDirectory, sharedDatabase: sharedDatabase, connectionSettings: connectionSettings);

   ///<summary>Starts the endpoint host process hosting a registry server of the registry across machines<br/>
   /// (<see cref="EndpointHostProcessProgram.RegistryServerMode"/>), which writes the address it listens at to a file in<br/>
   /// <paramref name="workDirectory"/>: see <see cref="AwaitRegistryServerAddress"/>. With <paramref name="enableAcceptRestriction"/>,<br/>
   /// on Linux, the process forbids itself to accept connections on request: see <see cref="DisableRegistryServerAcceptAsync"/>.</summary>
   internal static EndpointHostProcessHandle StartRegistryServer(DirectoryInfo workDirectory, bool enableAcceptRestriction = false) =>
      new($"{EndpointHostProcessProgram.RegistryServerMode} \"{workDirectory.FullName}\" {Environment.ProcessId}{(enableAcceptRestriction ? $" {EndpointHostProcessProgram.EnableAcceptRestriction}" : "")}",
          workDirectory);

   ///<summary>Starts the endpoint host process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing<br/>
   /// (<see cref="Program.TestingHostProcessMode"/>), with <paramref name="temporaryFolder"/> as its temp folder:<br/>
   /// see <see cref="AwaitTestingHostCreationAsync"/> and <see cref="EndTestProcessAsync"/>. It is started as a test runner starts a<br/>
   /// test process, with no <see cref="TestProcessDirectory.Variable"/> to inherit, unless <paramref name="parentTestDirectory"/><br/>
   /// gives the directory of the test process it is started by.</summary>
   internal static EndpointHostProcessHandle StartTestingHostProcess(DirectoryInfo temporaryFolder, bool skipHostDisposal,
                                                                                         DirectoryInfo? parentTestDirectory = null) =>
      new($"{EndpointHostProcessProgram.TestingHostProcessMode}{(skipHostDisposal ? $" {EndpointHostProcessProgram.SkipHostDisposal}" : "")}",
          environmentVariables: new Dictionary<string, string?>
                                {
                                   ["TEMP"] = temporaryFolder.FullName,
                                   ["TMP"] = temporaryFolder.FullName,
                                   ["TMPDIR"] = temporaryFolder.FullName,
                                   [TestProcessDirectory.Variable] = parentTestDirectory?.FullName
                                });

   ///<summary>Starts the endpoint host process standing in for a test process of a consumer of Compze.Tessaging.Hosting.Testing whose<br/>
   /// testing host runs an exactly-once endpoint with a tommand runner, in an environment of the test's own that binds the endpoint's<br/>
   /// database (<see cref="Program.UseEndpointDatabase"/>): the one <paramref name="sharedDatabase"/><br/>
   /// shares. Its temp folder is <paramref name="temporaryFolder"/>, and the folder of the account running it, where the account's<br/>
   /// production endpoints store their files, is <paramref name="accountFolder"/>. See <see cref="AwaitEndpointAddressAsync"/> and<br/>
   /// <see cref="EndTestProcessAsync"/>.</summary>
   internal static EndpointHostProcessHandle StartTestingHostWithEndpointDatabase(DirectoryInfo temporaryFolder, DirectoryInfo accountFolder,
                                                                                                                   SharedReservation sharedDatabase) =>
      new($"{EndpointHostProcessProgram.TestingHostProcessMode} {EndpointHostProcessProgram.UseEndpointDatabase}",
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
   readonly DirectoryInfo? _registryServerAddressDirectory;

   ///<param name="arguments">The process's command line arguments, after the path of its dll.</param>
   ///<param name="registryServerAddressDirectory">Where a process that hosts a registry server writes its address, if it hosts one.</param>
   ///<param name="accountDirectory">The local application data folder of the account running the process, if not this process's.</param>
   ///<param name="sharedDatabase">The database this specification's pool shares with the process, if any: see <see cref="EndpointHostProcessProgram.SharedReservationVariable"/>.</param>
   ///<param name="connectionSettings">The driver's settings for the process's connections to <paramref name="sharedDatabase"/>, if any.</param>
   ///<param name="environmentVariables">Environment variables the process gets other values of than this process's: none where the value is null.</param>
   EndpointHostProcessHandle(string arguments, DirectoryInfo? registryServerAddressDirectory = null, DirectoryInfo? accountDirectory = null, SharedReservation? sharedDatabase = null, string? connectionSettings = null,
                             IReadOnlyDictionary<string, string?>? environmentVariables = null)
   {
      _registryServerAddressDirectory = registryServerAddressDirectory;
      var startInfo = new ProcessStartInfo("dotnet", $"\"{GetEndpointHostProcessDll()}\" {arguments}")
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
      //resolves them from the directory this variable names - see Program.EnableNCrunchDependencyResolution in the endpoint host process.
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
            if(line == EndpointHostProcessProgram.SpecificationEndpointDiscovered) _specificationEndpointDiscovered.TrySetResult();
            if(line == EndpointHostProcessProgram.TestingHostCreated) _testingHostCreated.TrySetResult();
            if(line.StartsWith(EndpointHostProcessProgram.Published, StringComparison.Ordinal))
               GetPublicationCompletion(int.Parse(line[EndpointHostProcessProgram.Published.Length..], CultureInfo.InvariantCulture)).TrySetResult();
            if(line.StartsWith(EndpointHostProcessProgram.RegistryServerFailure, StringComparison.Ordinal))
               _registryServerFailure.TrySetResult(line[EndpointHostProcessProgram.RegistryServerFailure.Length..]);
            if(line.StartsWith(EndpointHostProcessProgram.EndpointStartedAt, StringComparison.Ordinal))
               _endpointStartedAt.TrySetResult(line[EndpointHostProcessProgram.EndpointStartedAt.Length..]);
            if(line.StartsWith(EndpointHostProcessProgram.EndpointFailure, StringComparison.Ordinal))
               _endpointFailure.TrySetResult(line[EndpointHostProcessProgram.EndpointFailure.Length..]);
         }),
         ChildProcessConsole.ReadOnDedicatedThreadAsync(_process.StandardError, "The endpoint host process's standard error", _standardError.Append));
   }

   ///<summary>Every conversation failure should first call this: when the endpoint host process died, the conversation fails as<br/>
   /// though no handler existed, and only the process's exit code and console output identify the failure.</summary>
   internal void ThrowIfProcessExited()
   {
      if(!_process.HasExited) return;
      //refactor: Synchronous callers can observe exit before the last console lines arrive. Await _consoleCaptured
      //   when converting those callers to async, or have them use AwaitWhileItRunsAsync. WaitForExitAsync and
      //   AwaitWhileItRunsAsync already do so.
      throw new InvalidOperationException($"The endpoint host process exited prematurely with exit code {_process.ExitCode}.{Environment.NewLine}{ConsoleOutput}");
   }

   static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(60);
   static readonly TimeSpan AddressPollInterval = TimeSpan.FromMilliseconds(50);

   ///<summary>The address the registry server hosted by a process that <see cref="StartRegistryServer"/> started listens<br/>
   /// at, once it has written it.</summary>
   internal IPEndPoint AwaitRegistryServerAddress()
   {
      var addressFile = new FileInfo(Path.Combine(_registryServerAddressDirectory._assert().NotNull().FullName, EndpointHostProcessProgram.RegistryServerAddressFileName));
      var deadline = DateTime.UtcNow + StartupTimeout;
      string? address;
      while(!File.Exists(addressFile.FullName) || (address = TryReadSharedFile(addressFile)) == null)
      {
         ThrowIfProcessExited();
         if(DateTime.UtcNow > deadline) throw new TimeoutException($"The endpoint host process wrote no registry server address that could be read within {StartupTimeout}.{Environment.NewLine}{ConsoleOutput}");
         Thread.Sleep(AddressPollInterval);
      }
      return IPEndPoint.Parse(address);
   }

   ///<summary>Reads <paramref name="file"/>, sharing it with whatever else holds it, or returns null if a process holds it in a way<br/>
   /// that blocks shared reads: something on a Windows runner of CI run 49218428951 held the address file, just renamed into<br/>
   /// place, for a moment, failing the read with "being used by another process".</summary>
   static string? TryReadSharedFile(FileInfo file)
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

   ///<summary>Windows reports ERROR_SHARING_VIOLATION in <see cref="Exception.HResult"/> when another<br/>
   /// process has the file open with an incompatible sharing mode.</summary>
   const int SharingViolation = unchecked((int)0x80070020);

   ///<summary>Requests the registry server process to disable accepting connections. Completes after<br/>
   /// the process confirms that the restriction is active.</summary>
   internal async Task DisableRegistryServerAcceptAsync(CancellationToken cancellationToken)
   {
      await _process.StandardInput.WriteLineAsync(EndpointHostProcessProgram.ForbidAccepting);
      await AwaitProcessSignalAsync(_acceptingForbidden.Task.WaitAsync(cancellationToken), "forbid itself to accept connections", cancellationToken);
   }

   ///<summary>The full name of the type of what the registry server's <see cref="Compze.Hosting.AcrossMachines.EndpointRegistryServer.Stopped"/> task<br/>
   /// failed with, once the process hosting it, which <see cref="StartRegistryServer"/> started, has said that the server<br/>
   /// stopped on a failure.</summary>
   internal async Task<string> AwaitRegistryServerFailureTypeAsync(CancellationToken cancellationToken)
   {
      await AwaitProcessSignalAsync(_registryServerFailure.Task.WaitAsync(cancellationToken), "say that its registry server stopped on a failure", cancellationToken);
      return await _registryServerFailure.Task;
   }

   ///<summary>The id of the endpoint host process.</summary>
   internal int ProcessId => _process.Id;

   ///<summary>The address the process's endpoint listens at, once the endpoint has started.</summary>
   internal async Task<string> AwaitEndpointAddressAsync(CancellationToken cancellationToken)
   {
      await AwaitProcessSignalAsync(_endpointStartedAt.Task.WaitAsync(cancellationToken), "start its endpoint", cancellationToken);
      return await _endpointStartedAt.Task;
   }

   ///<summary>The messages of what the process's endpoint stopped on, on one line, once the process has said that its endpoint<br/>
   /// stopped on a failure.</summary>
   internal async Task<string> AwaitEndpointFailureAsync(CancellationToken cancellationToken)
   {
      await AwaitProcessSignalAsync(_endpointFailure.Task.WaitAsync(cancellationToken), "say that its endpoint stopped on a failure", cancellationToken);
      return await _endpointFailure.Task;
   }

   ///<summary>Waits for the exactly-once child to reach its announcement, or reports its exit or startup timeout with its console output.</summary>
   internal async Task AwaitReadyToAnnounceAsync(NamedPipeServerStream permission)
   {
      using var startupCancellation = new CancellationTokenSource(StartupTimeout);
      await AwaitProcessSignalAsync(permission.WaitForConnectionAsync(startupCancellation.Token), "reach address announcement", startupCancellation.Token);
   }

   ///<summary>Waits for <paramref name="signal"/> while the process runs. If the process exits first, reports<br/>
   /// its exit code and console output. On timeout, reports the output and captures a process dump.<br/>
   /// <paramref name="operation"/> describes the expected action.</summary>
   internal async Task AwaitProcessSignalAsync(Task signal, string operation, CancellationToken cancellationToken)
   {
      var exited = _process.WaitForExitAsync(cancellationToken);
      await Task.WhenAny(signal, exited);
      if(signal.IsCompletedSuccessfully) return;

      if(_process.HasExited)
      {
         await _consoleCaptured;
         throw new InvalidOperationException($"The endpoint host process did not {operation}: it exited first, with exit code {_process.ExitCode}.{Environment.NewLine}{ConsoleOutput}");
      }

      if(cancellationToken.IsCancellationRequested)
         throw new TimeoutException($"The endpoint host process did not {operation} in time, and is still running. {CaptureProcessDump(operation)}{Environment.NewLine}{ConsoleOutput}");

      await signal;
   }

   ///<summary>Where the dump of this process is: or, when the process's diagnostics server couldn't write it, such as when the process<br/>
   /// exited meanwhile, why not. A failure to dump must not hide the failure the dump was to explain.</summary>
   string CaptureProcessDump(string operation)
   {
      try
      {
         return $"Its dump is at {TestProcessDump.WriteProcessDump(_process.Id, $"Endpoint host process did not {operation}").FullName}.";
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
      AwaitProcessSignalAsync(_outsideWorkerStarted.Task.WaitAsync(cancellationToken), "start its outside worker", cancellationToken);

   ///<summary>Waits until a process hosting a <see cref="EndpointHostProcessProgram.BestEffortPublisherComposition"/> has discovered the<br/>
   /// specification's endpoint.</summary>
   internal Task AwaitSpecificationEndpointDiscoveryAsync(CancellationToken cancellationToken) =>
      AwaitProcessSignalAsync(_specificationEndpointDiscovered.Task.WaitAsync(cancellationToken), "discover the specification's endpoint", cancellationToken);

   ///<summary>Has a process hosting a <see cref="EndpointHostProcessProgram.BestEffortPublisherComposition"/> publish the tevent numbered<br/>
   /// <paramref name="number"/>, and waits until the publish has committed.</summary>
   internal async Task PublishAsync(int number, CancellationToken cancellationToken)
   {
      await _process.StandardInput.WriteLineAsync(EndpointHostProcessProgram.Publish + number.ToString(CultureInfo.InvariantCulture));
      await AwaitProcessSignalAsync(GetPublicationCompletion(number).Task.WaitAsync(cancellationToken), $"publish tevent {number}", cancellationToken);
   }

   TaskCompletionSource GetPublicationCompletion(int number) => _published.GetOrAdd(number, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

   ///<summary>Waits until a process that <see cref="StartTestingHostProcess"/> started has made its testing host.</summary>
   internal Task AwaitTestingHostCreationAsync(CancellationToken cancellationToken) =>
      AwaitProcessSignalAsync(_testingHostCreated.Task.WaitAsync(cancellationToken), "make its testing host", cancellationToken);

   ///<summary>Ends a process that <see cref="StartTestingHostProcess"/> started as a test process ends once its tests<br/>
   /// have run, by ending its standard input, and returns its exit code once it has exited.</summary>
   internal async Task<int> EndTestProcessAsync(CancellationToken cancellationToken)
   {
      _process.StandardInput.Close();
      return await WaitForExitAsync(cancellationToken);
   }

   ///<summary>Has a process hosting a <see cref="Program.StopOnRequestComposition"/> hand its endpoint over to a successor<br/>
   /// that announces it within <paramref name="successorAnnouncementTimeout"/>, and returns once the process has exited, as it does once it has<br/>
   /// handed over.</summary>
   internal Task HandOverToSuccessorAsync(TimeSpan successorAnnouncementTimeout, CancellationToken cancellationToken) =>
      SendStopCommandAsync(EndpointHostProcessProgram.HandOverToSuccessorCommand + ((int)successorAnnouncementTimeout.TotalMilliseconds).ToString(CultureInfo.InvariantCulture), cancellationToken);

   ///<summary>Has a process hosting a <see cref="Program.StopOnRequestComposition"/> stop its endpoint with no successor,<br/>
   /// and returns once the process has exited, as it does once its endpoint has stopped.</summary>
   internal Task StopWithoutSuccessorAsync(CancellationToken cancellationToken) =>
      SendStopCommandAsync(EndpointHostProcessProgram.StopWithoutSuccessorCommand, cancellationToken);

   async Task SendStopCommandAsync(string line, CancellationToken cancellationToken)
   {
      await _process.StandardInput.WriteLineAsync(line);
      var exitCode = await WaitForExitAsync(cancellationToken);
      if(exitCode != 0) throw new InvalidOperationException($"The endpoint host process failed to stop its endpoint as requested by '{line}': it exited with exit code {exitCode}.{Environment.NewLine}{ConsoleOutput}");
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

   ///<summary>Locates <c>Compze.Tests.SameMachine.EndpointHostProcess.dll</c> beside its own dependencies.<br/>
   /// A normal build uses the sibling output folder. NCrunch uses the loaded assembly's workspace<br/>
   /// with its referenced assemblies copied alongside it.</summary>
   static string GetEndpointHostProcessDll()
   {
      if(NCrunchEnvironment.NCrunchIsResident())
      {
         var workspaceDll = typeof(HostProcessTommand).Assembly.Location;
         var hasLocalDependencies = File.Exists(Path.Combine(Path.GetDirectoryName(workspaceDll)._assert().NotNull(), "Compze.Tessaging.dll"));
         return hasLocalDependencies
                   ? workspaceDll
                   : throw new FileNotFoundException($"The endpoint host process's NCrunch workspace output '{workspaceDll}' is missing its dependencies, so it cannot run standalone. Its .v3.ncrunchproject file must set CopyReferencedAssembliesToWorkspace to True.");
      }

      var siblingOutputDll = Path.Combine(AppContext.BaseDirectory.Replace("Compze.Tessaging.IntegrationSpecifications", "Compze.Tests.SameMachine.EndpointHostProcess", StringComparison.Ordinal),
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
