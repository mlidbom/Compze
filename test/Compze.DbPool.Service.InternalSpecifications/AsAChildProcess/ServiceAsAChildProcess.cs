using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.Processes;
using Xunit;

namespace Compze.DbPool.Service.InternalSpecifications.AsAChildProcess;

///<summary>A DbPool service run as a child process of the specification's, as a consumer that installs no service runs one over its own SQL<br/>
/// server: the service's program, started with <c>run --configuration &lt;file&gt; --address-file &lt;file&gt; --stop-when-stdin-closes</c>, its<br/>
/// standard input kept open until it should stop. It runs as Compze.Tests.DbPoolService.ChildProcess.Internals runs it, for the specification's<br/>
/// own pool, beside the service that owns the SQL instance.</summary>
sealed class ServiceAsAChildProcess : IAsyncDisposable
{
   static readonly TimeSpan PatienceWithAStartOrAStop = TimeSpan.FromMinutes(1);

   readonly DirectoryInfo _folder;
   readonly Process _process;
   readonly ConcurrentQueue<string> _output = new();
   readonly Task _whatItWroteIsAllRead;

   ServiceAsAChildProcess(DirectoryInfo folder, Process process)
   {
      _folder = folder;
      _process = process;
      _whatItWroteIsAllRead = KeepWhatItWrites();
   }

   ///<summary>The file the service writes its address to once it runs, and deletes as it stops.</summary>
   internal FileInfo AddressFile => new(Path.Combine(_folder.FullName, "address"));

   ///<summary>The address the service wrote to its address file: what <c>COMPOSABLE_DBPOOL_SERVICE</c> points pools at.</summary>
   internal IPEndPoint Address { get; private set; } = null!;

   ///<summary>The .NET runtime's switch that completes socket operations on the thread that waits for sockets' events, rather than on the<br/>
   /// thread pool: CI sets it for the specifications that hold every thread of this process's pool, and a child process would inherit it.</summary>
   ///<remarks>The service runs as it does where it is installed, without it. With it, MySqlConnector deadlocks the service as it stops: the<br/>
   /// continuation of a MySQL statement the stop cancelled runs on that thread, and finishes the query with a synchronous read of its socket,<br/>
   /// which waits for that very thread. Seen in CI run 47288628887's dumps of the child: <c>SocketAsyncEngine.EventLoop</c>,<br/>
   /// <c>MySqlDataReader.DisposeAsync</c>, <c>ServerSession.FinishQuerying</c>, a synchronous <c>SslStream.Read</c>.</remarks>
   const string InlineSocketCompletionsVariable = "DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS";

   ///<summary>Starts the service of the pool <paramref name="poolName"/> with <paramref name="configuration"/> as its configuration file, and<br/>
   /// waits for it to write its address. It runs without the <see cref="InlineSocketCompletionsVariable"/> of this process.</summary>
   internal static async Task<ServiceAsAChildProcess> StartAsync(string poolName, string configuration)
   {
      var folder = Directory.CreateTempSubdirectory("dbpool-service-as-a-child-process-");
      var configurationFile = Path.Combine(folder.FullName, "configuration.json");
      await File.WriteAllTextAsync(configurationFile, configuration);
      var startInfo = new ProcessStartInfo(TheDotnetHost)
      {
         RedirectStandardInput = true,
         RedirectStandardOutput = true,
         RedirectStandardError = true,
         UseShellExecute = false,
         CreateNoWindow = true
      };
      foreach(var argument in new[] { TheServicesProgram(), poolName, "run", "--configuration", configurationFile, "--address-file", Path.Combine(folder.FullName, "address"), "--stop-when-stdin-closes" })
         startInfo.ArgumentList.Add(argument);
      startInfo.Environment.Remove(InlineSocketCompletionsVariable);
      var service = new ServiceAsAChildProcess(folder, Process.Start(startInfo)!);
      service.Address = await service.AddressOnceWrittenAsync();
      return service;
   }

   ///<summary>The .NET host that runs <see cref="TheServicesProgram"/>: the one that runs these specifications.</summary>
   internal static string TheDotnetHost => Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";

   ///<summary>The service's program as the specifications run it, <c>Compze.Tests.DbPoolService.ChildProcess.Internals.dll</c>, in its project's own<br/>
   /// output folder, where its build put the service with every dependency it has, as a tool package carries them. A copy in this project's<br/>
   /// output can't run: this project takes some of the service's dependencies from the ASP.NET Core shared framework, so the build copies<br/>
   /// them nowhere here, and the service's dependency file names them. That output folder is this one with the program's project folder in<br/>
   /// place of this project's.</summary>
   internal static string TheServicesProgram()
   {
      const string programsProject = "Compze.Tests.DbPoolService.ChildProcess.Internals";
      var program = Path.Combine(AppContext.BaseDirectory.Replace("Compze.DbPool.Service.InternalSpecifications", programsProject, StringComparison.Ordinal), $"{programsProject}.dll");
      return File.Exists(program) ? program : throw new FileNotFoundException($"The build output of the DbPool service's program for the specifications was not found at '{program}'. Building the solution produces it.");
   }

   ///<summary>Keeps what the service writes to its console, read on threads of its own (<see cref="ChildProcessConsole"/>): a specification<br/>
   /// that holds every thread of this process's pool must not keep the service from writing. Completes once both streams have ended.</summary>
   Task KeepWhatItWrites() =>
      Task.WhenAll(ChildProcessConsole.ReadOnAThreadOfItsOwn(_process.StandardOutput, "The DbPool service child process's standard output", _output.Enqueue),
                   ChildProcessConsole.ReadOnAThreadOfItsOwn(_process.StandardError, "The DbPool service child process's standard error", _output.Enqueue));

   async Task<IPEndPoint> AddressOnceWrittenAsync()
   {
      var deadline = DateTime.UtcNow + PatienceWithAStartOrAStop;
      while(!AddressFile.Exists)
      {
         if(_process.HasExited) throw new InvalidOperationException($"The service exited with {_process.ExitCode} before it wrote its address. It wrote:{Environment.NewLine}{WhatItWrote}");
         if(DateTime.UtcNow > deadline) throw new TimeoutException($"The service didn't write its address within {PatienceWithAStartOrAStop}. It wrote:{Environment.NewLine}{WhatItWrote}");
         await Task.Delay(TimeSpan.FromMilliseconds(100));
      }
      return IPEndPoint.Parse(await File.ReadAllTextAsync(AddressFile.FullName));
   }

   string WhatItWrote => string.Join(Environment.NewLine, _output);

   ///<summary>Closes the service's standard input, as its parent ending does too, and returns its exit code once it has exited. When that<br/>
   /// isn't 0, what the service wrote goes to the specification's output, where a failure shows it: such as the exception that ended it.</summary>
   internal async Task<int> CloseItsStandardInputAndAwaitItsExitAsync()
   {
      _process.StandardInput.Close();
      await AwaitItsExitAsync();
      if(_process.ExitCode != 0) TestContext.Current.TestOutputHelper?.WriteLine($"The DbPool service exited with exit code {_process.ExitCode}. It wrote:{Environment.NewLine}{WhatItWrote}");
      return _process.ExitCode;
   }

   ///<summary>Ends the service's process at once, as a parent killing it does, and waits for it to have ended.</summary>
   internal async Task KillAsync()
   {
      _process.Kill();
      await AwaitItsExitAsync();
   }

   ///<summary>Waits until the service has exited, and what it wrote has all been read. A service that hasn't exited within<br/>
   /// <see cref="PatienceWithAStartOrAStop"/> is dumped (<see cref="TestProcessDump"/>) while it still runs, then killed, so that it outlives<br/>
   /// no specification, and the exception says what it wrote.</summary>
   async Task AwaitItsExitAsync()
   {
      using var patience = new CancellationTokenSource(PatienceWithAStartOrAStop);
      try
      {
         await _process.WaitForExitAsync(patience.Token);
      }
      catch(OperationCanceledException) when(patience.IsCancellationRequested)
      {
         var dump = TestProcessDump.WriteOfTheProcess(_process.Id, "DbPool service child process not exiting");
         _process.Kill(entireProcessTree: true);
         throw new TimeoutException($"The service didn't exit within {PatienceWithAStartOrAStop}. A dump of it, taken then, was written to: {dump.FullName}{Environment.NewLine}It wrote:{Environment.NewLine}{WhatItWrote}");
      }

      await _whatItWroteIsAllRead.WaitAsync(patience.Token);
   }

   ///<summary>Stops the service as its parent normally does, by closing its standard input, unless it has ended already.</summary>
   public async ValueTask DisposeAsync()
   {
      if(!_process.HasExited) await CloseItsStandardInputAndAwaitItsExitAsync();
      _process.Dispose();
      _folder.Delete(recursive: true);
   }
}
