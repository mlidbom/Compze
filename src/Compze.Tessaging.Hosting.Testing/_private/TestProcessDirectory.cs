using System.Globalization;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>Temporary storage for the test process, including each <see cref="TestingEndpointHost"/>'s registry.<br/>
/// Shared tommand runner locks are stored separately by <see cref="TestTommandRunnerLockEnvironment"/>.</summary>
///<remarks>The environment variable <see cref="Variable"/> names it. A process that finds the variable naming another directory, as a<br/>
/// process a test starts inherits it, stores its files in that one, beside those of the test process it coordinates with, and leaves<br/>
/// deleting it to that process. Compze's specification harness finds its directory through the same variable, so that a test process<br/>
/// has one such directory, which exits with it.</remarks>
///<remarks>It is named by the process's id, which no other running process has. A directory that a process killed earlier left<br/>
/// under the same id is this process's to use, and to delete.</remarks>
///<remarks>A file the process still holds open as it exits, such as one of a host that was never disposed, can't be deleted on Windows:<br/>
/// the rest is deleted, and what remains is written to standard error, which the test runner stores with the run's output. A process<br/>
/// that is killed, or crashes, leaves its directory behind.</remarks>
static class TestProcessDirectory
{
   ///<summary>The environment variable that names the directory.</summary>
   const string Variable = "COMPZE_TEST_PROCESS_DIRECTORY";
   ///<summary>The <see cref="AppContext"/> data that says the directory has been deleted as the process exits.</summary>
   const string CleanupFlagKey = "Compze.TestProcessDirectory.DeletedAsTheProcessExited";

   static readonly Lazy<DirectoryInfo> ProcessDirectory = new(GetProcessDirectory);

   ///<summary>The directory <paramref name="name"/> in the test process's directory, created if it doesn't exist.</summary>
   internal static DirectoryInfo GetOrCreateSubdirectory(string name) => Directory.CreateDirectory(Path.Combine(ProcessDirectory.Value.FullName, name));

   static DirectoryInfo GetProcessDirectory()
   {
      var processDirectoryPath = Path.Combine(Path.GetTempPath(), "Compze", "Tests", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
      var inheritedDirectoryPath = Environment.GetEnvironmentVariable(Variable);
      if(inheritedDirectoryPath != null && inheritedDirectoryPath != processDirectoryPath) return new DirectoryInfo(inheritedDirectoryPath);

      Environment.SetEnvironmentVariable(Variable, processDirectoryPath);
      AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteOnProcessExit(new DirectoryInfo(processDirectoryPath));
      return new DirectoryInfo(processDirectoryPath);
   }

   ///<summary>Deletes <paramref name="directory"/>, unless another piece of Compze's testing code in the process has already done so.<br/>
   /// As the process exits, nothing is left to report a failure to but standard error.</summary>
   static void DeleteOnProcessExit(DirectoryInfo directory)
   {
      //Handlers of ProcessExit run one after another, on one thread, so the first to run is the one that deletes.
      if(AppContext.GetData(CleanupFlagKey) is true) return;
      AppContext.SetData(CleanupFlagKey, true);

      if(!directory.Exists) return;
      try
      {
         directory.Delete(recursive: true);
      }
#pragma warning disable CA1031 // The process is exiting: standard error, where the test runner stores it, is the only place left to report the failure.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         Console.Error.WriteLine($"""
                                  Compze couldn't delete all of the test process's directory {directory.FullName} as the process exited: {exception.Message}
                                  A file still open, such as one of a TestingEndpointHost that was never disposed, can't be deleted. Left behind:
                                  {string.Join(Environment.NewLine, directory.EnumerateFiles("*", SearchOption.AllDirectories).Select(it => it.FullName))}
                                  """);
      }
   }
}
