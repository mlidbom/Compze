using System.Globalization;

namespace Compze.Tests.Infrastructure.FileSystem;

///<summary>The directory, under the temp folder, that holds every file Compze's specifications and their harness make in a test process,<br/>
/// such as each <see cref="TemporaryDirectory"/>. The process deletes it, with everything in it, as it exits, so that a test run leaves<br/>
/// nothing behind in the temp folder: a specification needn't delete what it makes there.</summary>
///<remarks>It is the same directory as that of Compze.Tessaging.Hosting.Testing, which stores each testing host's endpoint registry there. That package<br/>
/// can't share its code for it, so each has its own, and they agree through the environment variable <see cref="Variable"/>, which<br/>
/// names the directory, and by deriving its name alike. A process that finds the variable naming another directory, as a process a<br/>
/// test starts inherits it, stores its files in that one, beside those of the test process it coordinates with, and leaves deleting it<br/>
/// to that process.</remarks>
///<remarks>It is named by the process's id, which no other running process has. A directory that a process killed earlier left<br/>
/// under the same id is this process's to use, and to delete.</remarks>
///<remarks>A file the process still holds open as it exits, such as one of an endpoint registry that was never disposed, can't be deleted on<br/>
/// Windows: the rest is deleted, and what remains is written to standard error, with the processes that hold it, where the test runner<br/>
/// stores it with the run's output. A process that is killed, or crashes, leaves its directory behind.</remarks>
public static class TestProcessDirectory
{
   ///<summary>The environment variable that names the directory, which a process the test process starts inherits.</summary>
   public const string Variable = "COMPZE_TEST_PROCESS_DIRECTORY";
   ///<summary>The <see cref="AppContext"/> data that says the directory has been deleted as the process exits.</summary>
   const string CleanupFlagKey = "Compze.TestProcessDirectory.DeletedAsTheProcessExited";

   static readonly Lazy<DirectoryInfo> ProcessDirectory = new(GetProcessDirectory);

   ///<summary>The directory <paramref name="name"/> in the test process's directory, created if it doesn't exist.</summary>
   public static DirectoryInfo GetOrCreateSubdirectory(string name) => Directory.CreateDirectory(Path.Combine(ProcessDirectory.Value.FullName, name));

   ///<summary>A directory of its own in <see cref="GetOrCreateSubdirectory"/> <paramref name="name"/>, which no one has created yet: for a<br/>
   /// specification whose code under test creates the directory it is given.</summary>
   public static DirectoryInfo GetUnusedSubdirectoryPath(string name) => new(Path.Combine(GetOrCreateSubdirectory(name).FullName, Guid.NewGuid().ToString("N")));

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
                                  A file still open, such as one of an endpoint registry that was never disposed, can't be deleted. Left behind:
                                  {FileHolderDiagnostics.DescribeDirectoryFileHolders(directory)}
                                  """);
      }
   }
}
