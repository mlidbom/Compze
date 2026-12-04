using System.Net;
using Compze.DbPool.Service._private.Instances;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private;

///<summary>The <c>run</c> command: runs the service in the foreground until it is told to stop, as a person runs it in a console, or as a<br/>
/// program runs it as a child process of its own, such as a test run over its own SQL server.</summary>
///<remarks>A child process needs to tell its parent where it runs, when the operating system picked its port, and to end with its parent:<br/>
/// <c>--address-file</c> and <c>--stop-when-stdin-closes</c> are for that. Ending it any other way, even killing it, loses nothing: the<br/>
/// reservations are in its memory alone, the SQL server ends its lock with its connection, and the next service to own the instance resets<br/>
/// the databases it finds.</remarks>
sealed class RunCommand
{
   readonly FileInfo _configurationFile;
   readonly FileInfo? _addressFile;
   readonly bool _stopsWhenStandardInputCloses;

   RunCommand(FileInfo configurationFile, FileInfo? addressFile, bool stopsWhenStandardInputCloses)
   {
      _configurationFile = configurationFile;
      _addressFile = addressFile;
      _stopsWhenStandardInputCloses = stopsWhenStandardInputCloses;
   }

   internal const string Usage = """
                                   run [--configuration <file>] [--address-file <file>] [--stop-when-stdin-closes]
                                       Runs the service in the foreground until stopped (Ctrl+C), as the configuration file says: by default
                                       %ProgramData%\Compze.DbPool.Service\configuration.json. Where the file doesn't exist, it writes one to fill in,
                                       and stops.
                                       --address-file: once the service runs, it writes there the value of a test project's CompzeDbPoolService that
                                           points pools at it, such as 127.0.0.1:52817, and deletes the file as it stops. Name a file that doesn't exist yet.
                                       --stop-when-stdin-closes: it stops when its standard input ends, as when the process that started it closes
                                           it, or ends.
                                 """;

   ///<summary>The command that <paramref name="options"/>, what follows <c>run</c> on the command line, describe, or null when they are no<br/>
   /// options of it.</summary>
   internal static RunCommand? Parse(IReadOnlyList<string> options, FileInfo defaultConfigurationFile)
   {
      var configurationFile = defaultConfigurationFile;
      FileInfo? addressFile = null;
      var stopsWhenStandardInputCloses = false;
      for(var at = 0; at < options.Count; at++)
      {
         switch(options[at])
         {
            case "--configuration" when at + 1 < options.Count:
               configurationFile = new FileInfo(options[++at]);
               break;
            case "--address-file" when at + 1 < options.Count:
               addressFile = new FileInfo(options[++at]);
               break;
            case "--stop-when-stdin-closes":
               stopsWhenStandardInputCloses = true;
               break;
            default:
               return null;
         }
      }

      return new RunCommand(configurationFile, addressFile, stopsWhenStandardInputCloses);
   }

   ///<summary>The command <c>run --configuration &lt;<paramref name="configurationFile"/>&gt; --stop-when-stdin-closes</c>.</summary>
   internal static RunCommand UntilTheStandardInputEnds(FileInfo configurationFile) => new(configurationFile, addressFile: null, stopsWhenStandardInputCloses: true);

   ///<summary>Runs the service of the pool <paramref name="poolName"/> until it is told to stop, or stops on a failure: returns the exit code of<br/>
   /// the program, 0 when it was told to. The pool is the <see cref="DbPoolServiceConfiguration.DefaultPoolName"/>, but for a service the<br/>
   /// specifications run as a child process.</summary>
   internal async Task<int> RunAsync(string configurationToFillIn, string poolName)
   {
      if(!_configurationFile.Exists)
      {
         _configurationFile.Directory!.Create();
         await File.WriteAllTextAsync(_configurationFile.FullName, configurationToFillIn).caf();
         await Console.Error.WriteLineAsync($"There was no configuration at {_configurationFile.FullName}. One to fill in is there now: fill it in, and run the service again.").caf();
         return 1;
      }

      _addressFile?.Delete();
      DbPoolService service;
      try
      {
#pragma warning disable CA2000 // Disposed through what caf() wraps it in, as the awaits of this program are made.
         service = await DbPoolService.StartAsync(DbPoolServiceConfiguration.FromFile(_configurationFile, poolName)).caf();
#pragma warning restore CA2000
      }
      catch(AnotherServiceOwnsTheInstanceException refused)
      {
         await Console.Error.WriteLineAsync($"The DbPool service didn't start. {refused.Message}").caf();
         return 1;
      }

      await using var _ = service.caf();
      try
      {
         await WriteTheAddressFileAsync(service.Address).caf();
         Console.WriteLine($"The DbPool service runs: <{DbPoolServiceRegistry.ProjectSetting}>{service.Address}</{DbPoolServiceRegistry.ProjectSetting}> in a test project points its pools at it. {HowToStopIt}");
         if(await Task.WhenAny(ToldToStopAsync(), service.Stopped).caf() != service.Stopped) return 0;
         await Console.Error.WriteLineAsync($"The DbPool service stopped on a failure: {service.Stopped.Exception}").caf();
         return 1;
      }
      finally
      {
         _addressFile?.Delete();
      }
   }

   string HowToStopIt => _stopsWhenStandardInputCloses ? "Ctrl+C, or the end of its standard input, stops it." : "Ctrl+C stops it.";

   ///<summary>Writes <paramref name="address"/> to the address file, if the command names one: whole, so that a parent waiting for the file<br/>
   /// never reads a part of it.</summary>
   async Task WriteTheAddressFileAsync(IPEndPoint address)
   {
      if(_addressFile == null) return;
      var beingWritten = new FileInfo($"{_addressFile.FullName}.being-written");
      await File.WriteAllTextAsync(beingWritten.FullName, address.ToString()).caf();
      beingWritten.MoveTo(_addressFile.FullName, overwrite: true);
   }

   Task ToldToStopAsync() => _stopsWhenStandardInputCloses ? Task.WhenAny(CtrlCPressedAsync(), StandardInputEndedAsync()) : CtrlCPressedAsync();

   static Task CtrlCPressedAsync()
   {
      var pressed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      Console.CancelKeyPress += (_, cancelKeyPress) =>
      {
         cancelKeyPress.Cancel = true; //The service stops by returning from Main, which disposes it and releases its locks, not by being terminated here.
         pressed.TrySetResult();
      };
      return pressed.Task;
   }

   ///<summary>Completes when the standard input ends: it reads and discards what comes until then, on a thread of its own, since a console's<br/>
   /// standard input can't be read asynchronously. A standard input that is the console of a console host that has ended, as when Windows<br/>
   /// ends the scheduled task that ran the service in a console host with no window, ends too (<see cref="AsALogonTask"/>).</summary>
   static Task StandardInputEndedAsync() => TaskCE.RunOnDedicatedThreadAsync(() =>
   {
      using var standardInput = Console.OpenStandardInput();
      var discarded = new byte[256];
      try
      {
         while(standardInput.Read(discarded) > 0) {}
      }
      catch(IOException consoleHostEnded) when(consoleHostEnded.HResult == ErrorPipeNotConnected)
      {
      }
   });

   ///<summary>Windows' <c>ERROR_PIPE_NOT_CONNECTED</c>, as an <see cref="IOException"/>'s <see cref="Exception.HResult"/>: "No process is on the<br/>
   /// other end of the pipe." What a read of the console's input fails with once its console host has ended.</summary>
   const int ErrorPipeNotConnected = unchecked((int)0x800700E9);
}
