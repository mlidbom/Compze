using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool._internal.Tasks;

namespace Compze.DbPool.Service._private;

///<summary>The DbPool service as a <see cref="LogonTask"/> of the user who installs it: Windows starts it when the user logs on, and it runs<br/>
/// with no window, as the user, reaching its SQL servers with the user's own Windows login where its configuration says so. It takes no<br/>
/// administrator's rights, where a Windows service does (<see cref="AsAWindowsService"/>). What it logs goes to <c>service.log</c> beside its<br/>
/// configuration file.</summary>
///<remarks>Ending the task, as <c>Stop-ScheduledTask Compze.DbPool.Service</c> does, ends the console host the service runs in. The service<br/>
/// reads that host's console as its standard input, finds it ended, and stops, as <c>run --stop-when-stdin-closes</c> does.</remarks>
static class AsALogonTask
{
   static string TaskName => InstalledDbPoolService.Name;

   static LogonTask TheTask => LogonTask.Named(TaskName);

   ///<summary>Registers the task, which reads <paramref name="configurationFile"/> each time it starts the service, and starts it. The<br/>
   /// configuration file must exist, and no task of the name may exist yet.</summary>
   internal static async Task<int> InstallAsync(FileInfo configurationFile)
   {
      if(!configurationFile.Exists)
      {
         await Console.Error.WriteLineAsync($"There is no configuration at {configurationFile.FullName}: run the service in the foreground once, which writes one to fill in, fill it in, and install it again.").caf();
         return 1;
      }

      if(await TheTask.ExistsAsync().caf())
      {
         await Console.Error.WriteLineAsync($"A scheduled task named {TaskName} exists already: 'compze-dbpool-service uninstall-logon-task' ends it and removes it, if it is this one.").caf();
         return 1;
      }

      return await TheTask.RegisterAndStartAsync("The Compze DbPool service, which lends its SQL servers' empty databases to tests.",
                                                 Environment.ProcessPath ?? throw new InvalidOperationException("This process has no path to run the logon task with."),
                                                 ["logon-task", "--configuration", configurationFile.FullName]).caf();
   }

   ///<summary>Ends the task, which stops the service, and removes it. Its configuration file and log stay.</summary>
   internal static async Task<int> UninstallAsync()
   {
      await TheTask.EndAsync().caf();
      return await TheTask.DeleteAsync().caf();
   }

   ///<summary>What the task runs: the service of the pool <paramref name="poolName"/>, until the console host it runs in ends. What it writes<br/>
   /// goes to <c>service.log</c> beside <paramref name="configurationFile"/>.</summary>
   internal static async Task<int> RunAsync(FileInfo configurationFile, string configurationToFillIn, string poolName)
   {
      using var log = new StreamWriter(Path.Combine(configurationFile.DirectoryName ?? throw new ArgumentException($"{configurationFile.FullName} is in no folder.", nameof(configurationFile)), "service.log"), append: true) { AutoFlush = true };
      Console.SetOut(log);
      Console.SetError(log);
      return await RunCommand.UntilTheStandardInputEnds(configurationFile).RunAsync(configurationToFillIn, poolName).caf();
   }
}
