using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using Compze.DbPool._internal.Tasks;

namespace Compze.DbPool.Service._private;

///<summary>A scheduled task of this machine's current user, which Windows starts when the user logs on, and which runs a console program<br/>
/// with no window: in a console host with no window of its own, <c>conhost.exe --headless</c>. Ending the task ends that console host.<br/>
/// It is registered, started, ended and removed with <c>schtasks.exe</c>, which needs no administrator's rights for a task of the user's own.</summary>
///<remarks>A console program that a scheduled task runs directly gets a window, which a hidden window style only minimizes where Windows<br/>
/// Terminal is the default terminal. A task that runs whether its user is logged on or not gets none, but takes administrator's rights to<br/>
/// register, and has no Windows login to reach a SQL server with.</remarks>
sealed class LogonTask
{
   static readonly XNamespace TaskSchema = "http://schemas.microsoft.com/windows/2004/02/mit/task";

   LogonTask(string name) => Name = name;

   internal static LogonTask Named(string name) => new(name);

   internal string Name { get; }

   internal async Task<bool> ExistsAsync() => await SchTasksAsync(echoItsOutput: false, "/Query", "/TN", Name).caf() == 0;

   ///<summary>Registers the task to run <paramref name="program"/> with <paramref name="arguments"/> each time the user logs on, for as long as<br/>
   /// it runs, and starts it: returns the exit code of <c>schtasks.exe</c>, 0 when it did.</summary>
   internal async Task<int> RegisterAndStartAsync(string description, string program, IReadOnlyList<string> arguments)
   {
      var definition = new FileInfo(Path.Combine(Path.GetTempPath(), $"{Name}-{Guid.NewGuid():N}.xml"));
      await File.WriteAllTextAsync(definition.FullName, DefinitionRunning(description, program, arguments).ToString(), Encoding.Unicode).caf();
      try
      {
         return await SchTasksAsync(echoItsOutput: true, "/Create", "/TN", Name, "/XML", definition.FullName).caf() is var created and not 0
                   ? created
                   : await SchTasksAsync(echoItsOutput: true, "/Run", "/TN", Name).caf();
      }
      finally
      {
         definition.Delete();
      }
   }

   ///<summary>Ends the task, if it runs, as <c>Stop-ScheduledTask</c> does: Windows ends the console host it runs in. Returns the exit code of<br/>
   /// <c>schtasks.exe</c>, 0 when it did.</summary>
   internal Task<int> EndAsync() => SchTasksAsync(echoItsOutput: true, "/End", "/TN", Name);

   ///<summary>Removes the task, which then never starts again: returns the exit code of <c>schtasks.exe</c>, 0 when it did. A task that runs<br/>
   /// goes on running.</summary>
   internal Task<int> DeleteAsync() => SchTasksAsync(echoItsOutput: true, "/Delete", "/TN", Name, "/F");

   ///<summary>The task's definition, in Task Scheduler's XML: started at the user's logon, as the user, with no administrator's rights, never<br/>
   /// ended for running long or for the machine going on battery, and not started again while it runs.</summary>
   XDocument DefinitionRunning(string description, string program, IReadOnlyList<string> arguments)
   {
      var user = $@"{Environment.UserDomainName}\{Environment.UserName}";
      return new XDocument(new XElement(TaskSchema + "Task",
                                        new XAttribute("version", "1.2"),
                                        new XElement(TaskSchema + "RegistrationInfo", new XElement(TaskSchema + "Description", description)),
                                        new XElement(TaskSchema + "Triggers",
                                                     new XElement(TaskSchema + "LogonTrigger",
                                                                  new XElement(TaskSchema + "Enabled", "true"),
                                                                  new XElement(TaskSchema + "UserId", user))),
                                        new XElement(TaskSchema + "Principals",
                                                     new XElement(TaskSchema + "Principal",
                                                                  new XAttribute("id", "Author"),
                                                                  new XElement(TaskSchema + "UserId", user),
                                                                  new XElement(TaskSchema + "LogonType", "InteractiveToken"),
                                                                  new XElement(TaskSchema + "RunLevel", "LeastPrivilege"))),
                                        new XElement(TaskSchema + "Settings",
                                                     new XElement(TaskSchema + "MultipleInstancesPolicy", "IgnoreNew"),
                                                     new XElement(TaskSchema + "DisallowStartIfOnBatteries", "false"),
                                                     new XElement(TaskSchema + "StopIfGoingOnBatteries", "false"),
                                                     new XElement(TaskSchema + "ExecutionTimeLimit", "PT0S"),
                                                     new XElement(TaskSchema + "Enabled", "true")),
                                        new XElement(TaskSchema + "Actions",
                                                     new XAttribute("Context", "Author"),
                                                     new XElement(TaskSchema + "Exec",
                                                                  new XElement(TaskSchema + "Command", Path.Combine(Environment.SystemDirectory, "conhost.exe")),
                                                                  new XElement(TaskSchema + "Arguments", $"--headless {string.Join(' ', new[] { program }.Concat(arguments).Select(Quoted))}")))));

      static string Quoted(string argument) => $"\"{argument}\"";
   }

   static async Task<int> SchTasksAsync(bool echoItsOutput, params string[] arguments)
   {
      var startInfo = new ProcessStartInfo("schtasks.exe") { UseShellExecute = false, RedirectStandardOutput = !echoItsOutput, RedirectStandardError = !echoItsOutput };
      foreach(var argument in arguments) startInfo.ArgumentList.Add(argument);
      using var schTasks = Process.Start(startInfo) ?? throw new InvalidOperationException("schtasks.exe didn't start.");
      if(!echoItsOutput) await Task.WhenAll(schTasks.StandardOutput.ReadToEndAsync(), schTasks.StandardError.ReadToEndAsync()).caf();
      await schTasks.WaitForExitAsync().caf();
      return schTasks.ExitCode;
   }
}
