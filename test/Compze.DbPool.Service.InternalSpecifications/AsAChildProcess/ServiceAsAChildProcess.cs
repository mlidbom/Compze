using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;

namespace Compze.DbPool.Service.InternalSpecifications.AsAChildProcess;

///<summary>A DbPool service run as a child process of the specification's, as a consumer that installs no service runs one over its own SQL<br/>
/// server: the service's program, from the specification's output, started with<br/>
/// <c>run --configuration &lt;file&gt; --address-file &lt;file&gt; --stop-when-stdin-closes</c>, its standard input kept open until it should stop.</summary>
sealed class ServiceAsAChildProcess : IAsyncDisposable
{
   static readonly TimeSpan PatienceWithAStartOrAStop = TimeSpan.FromMinutes(1);

   readonly DirectoryInfo _folder;
   readonly Process _process;
   readonly ConcurrentQueue<string> _output = new();

   ServiceAsAChildProcess(DirectoryInfo folder, Process process)
   {
      _folder = folder;
      _process = process;
   }

   ///<summary>The file the service writes its address to once it runs, and deletes as it stops.</summary>
   internal FileInfo AddressFile => new(Path.Combine(_folder.FullName, "address"));

   ///<summary>The address the service wrote to its address file: what <c>COMPOSABLE_DBPOOL_SERVICE</c> points pools at.</summary>
   internal IPEndPoint Address { get; private set; } = null!;

   ///<summary>Starts the service with <paramref name="configuration"/> as its configuration file, and waits for it to write its address.</summary>
   internal static async Task<ServiceAsAChildProcess> StartAsync(string configuration)
   {
      var folder = Directory.CreateTempSubdirectory("dbpool-service-as-a-child-process-");
      var configurationFile = Path.Combine(folder.FullName, "configuration.json");
      await File.WriteAllTextAsync(configurationFile, configuration);
      var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
      {
         RedirectStandardInput = true,
         RedirectStandardOutput = true,
         RedirectStandardError = true,
         UseShellExecute = false,
         CreateNoWindow = true
      };
      foreach(var argument in new[] { TheServicesProgram(), "run", "--configuration", configurationFile, "--address-file", Path.Combine(folder.FullName, "address"), "--stop-when-stdin-closes" })
         startInfo.ArgumentList.Add(argument);
      var service = new ServiceAsAChildProcess(folder, Process.Start(startInfo)!);
      service.KeepWhatItWrites();
      service.Address = await service.AddressOnceWrittenAsync();
      return service;
   }

   ///<summary><c>Compze.DbPool.Service.dll</c> in the service project's own output folder, as a tool package carries it with its own<br/>
   /// dependencies. The copy in this project's output can't run: this project takes some of the service's dependencies from the ASP.NET Core<br/>
   /// shared framework, so the build copies them nowhere here, and the service's dependency file names them. The service's output folder is<br/>
   /// this one with the service project's folder in place of this project's.</summary>
   static string TheServicesProgram()
   {
      var program = Path.Combine(AppContext.BaseDirectory.Replace(Path.Combine("test", "Compze.DbPool.Service.InternalSpecifications"), Path.Combine("src", "Compze.DbPool.Service"), StringComparison.Ordinal),
                                 "Compze.DbPool.Service.dll");
      return File.Exists(program) ? program : throw new FileNotFoundException($"The DbPool service's build output was not found at '{program}'. Building the solution produces it.");
   }

   void KeepWhatItWrites()
   {
      _process.OutputDataReceived += (_, line) => { if(line.Data != null) _output.Enqueue(line.Data); };
      _process.ErrorDataReceived += (_, line) => { if(line.Data != null) _output.Enqueue(line.Data); };
      _process.BeginOutputReadLine();
      _process.BeginErrorReadLine();
   }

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

   ///<summary>Closes the service's standard input, as its parent ending does too, and returns its exit code once it has exited.</summary>
   internal async Task<int> CloseItsStandardInputAndAwaitItsExitAsync()
   {
      _process.StandardInput.Close();
      await AwaitItsExitAsync();
      return _process.ExitCode;
   }

   ///<summary>Ends the service's process at once, as a parent killing it does, and waits for it to have ended.</summary>
   internal async Task KillAsync()
   {
      _process.Kill();
      await AwaitItsExitAsync();
   }

   async Task AwaitItsExitAsync()
   {
      using var patience = new CancellationTokenSource(PatienceWithAStartOrAStop);
      await _process.WaitForExitAsync(patience.Token);
   }

   ///<summary>Stops the service as its parent normally does, by closing its standard input, unless it has ended already.</summary>
   public async ValueTask DisposeAsync()
   {
      if(!_process.HasExited) await CloseItsStandardInputAndAwaitItsExitAsync();
      _process.Dispose();
      _folder.Delete(recursive: true);
   }
}
