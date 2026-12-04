using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Compze.DbPool.ServiceClient._internal;

///<summary>The DbPool service as installed on a Windows machine to start by itself, under the name <see cref="Name"/>: as a Windows service,<br/>
/// or as a scheduled task that starts when its user logs on. A pool that finds no service on its own machine tells how to start the one<br/>
/// installed there.</summary>
static class InstalledDbPoolService
{
   ///<summary>The name of the Windows service, and of the scheduled task, that run the DbPool service.</summary>
   internal static string Name => "Compze.DbPool.Service";

   ///<summary>How to start the DbPool service installed on this machine, in a sentence for each way it is installed, or null where it isn't.</summary>
   internal static string? HowToStartTheOneOnThisMachine()
   {
      if(!OperatingSystem.IsWindows()) return null;
      var howToStartIt = new List<string>();
      if(TheRegistryHasTheKey($@"SYSTEM\CurrentControlSet\Services\{Name}"))
         howToStartIt.Add($"A DbPool service is installed on this machine as the Windows service {Name}: start it, as 'Start-Service {Name}' does in an elevated prompt.");
      if(TheScheduledTaskExists())
         howToStartIt.Add($"A DbPool service is installed on this machine as the scheduled task {Name}, which starts when its user logs on: start it, as 'Start-ScheduledTask {Name}' does.");
      return howToStartIt.Count == 0 ? null : string.Join(" ", howToStartIt);
   }

   [SupportedOSPlatform("windows")]
   static bool TheRegistryHasTheKey(string key)
   {
      using var found = Registry.LocalMachine.OpenSubKey(key);
      return found != null;
   }

   ///<summary>Whether Task Scheduler keeps a task of the name in its root folder: by the file it keeps of it, which the user who registered<br/>
   /// it can see. The registry's cache of the tasks is closed to a user with no administrator's rights.</summary>
   static bool TheScheduledTaskExists() => File.Exists(Path.Combine(Environment.SystemDirectory, "Tasks", Name));
}
