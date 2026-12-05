namespace Compze.DbPool.Service._private;

///<summary>The service's log: what it does and what fails, a line each, with the time and how serious it is, on its standard output.<br/>
/// Run as a Windows service or as a logon task, the service sends its standard output to <c>service.log</c> beside its configuration file.</summary>
static class ServiceLog
{
   ///<summary>Something the service did that its operator may want to know, such as taking ownership of an instance.</summary>
   internal static void Info(string message) => Write("Info", message, failure: null);

   ///<summary>Something unusual that the service handled, such as a request it couldn't read.</summary>
   internal static void Warning(string message) => Write("Warning", message, failure: null);

   ///<summary><see cref="Warning(string)"/>, with the exception that tells what happened.</summary>
   internal static void Warning(Exception failure, string message) => Write("Warning", message, failure);

   ///<summary>A failure that cost something, such as a database the service retired, with the exception that tells what happened.</summary>
   internal static void Error(Exception failure, string message) => Write("Error", message, failure);

   static void Write(string howSerious, string message, Exception? failure) =>
      Console.Out.WriteLine(failure is null
                               ? $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {howSerious}: {message}"
                               : $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {howSerious}: {message}{Environment.NewLine}{failure}");
}
