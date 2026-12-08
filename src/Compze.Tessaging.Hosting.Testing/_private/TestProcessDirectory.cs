using System.Globalization;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>The directory, under the temp folder, that holds the files this package makes for a test process alone, such as each<br/>
/// <see cref="TestingEndpointHost"/>'s endpoint registry. The process deletes it, with everything in it, as it exits, so that a test<br/>
/// run leaves nothing behind in the temp folder. What test processes share is kept outside it, as the tommand runner locks are<br/>
/// (<see cref="EnvironmentWithoutTheTestingHostsEndpointRegistry"/>).</summary>
///<remarks>The environment variable <see cref="Variable"/> names it. A process that finds the variable naming another directory, as a<br/>
/// process a test starts inherits it, keeps its files in that one, beside those of the test process it coordinates with, and leaves<br/>
/// deleting it to that process. Compze's specification harness finds its directory through the same variable, so that a test process<br/>
/// has one such directory, which exits with it.</remarks>
///<remarks>It is named by the process's id, which no other running process has. A directory that a process killed earlier left<br/>
/// under the same id is this process's to use, and to delete.</remarks>
///<remarks>A file the process still holds open as it exits, such as one of a host that was never disposed, can't be deleted on Windows:<br/>
/// the rest is deleted, and what remains is written to standard error, which the test runner keeps with the run's output. A process<br/>
/// that is killed, or crashes, leaves its directory behind.</remarks>
static class TestProcessDirectory
{
   ///<summary>The environment variable that names the directory.</summary>
   const string Variable = "COMPZE_TEST_PROCESS_DIRECTORY";
   ///<summary>The <see cref="AppContext"/> data that says the directory has been deleted as the process exits.</summary>
   const string DeletedAsTheProcessExited = "Compze.TestProcessDirectory.DeletedAsTheProcessExited";

   static readonly Lazy<DirectoryInfo> TheDirectory = new(TheDirectoryOfThisProcess);

   ///<summary>The directory <paramref name="name"/> in the test process's directory, created if it doesn't exist.</summary>
   internal static DirectoryInfo Subdirectory(string name) => Directory.CreateDirectory(Path.Combine(TheDirectory.Value.FullName, name));

   static DirectoryInfo TheDirectoryOfThisProcess()
   {
      var directoryOfItsOwn = Path.Combine(Path.GetTempPath(), "Compze", "Tests", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
      var named = Environment.GetEnvironmentVariable(Variable);
      if(named != null && named != directoryOfItsOwn) return new DirectoryInfo(named);

      Environment.SetEnvironmentVariable(Variable, directoryOfItsOwn);
      AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteAsTheProcessExits(new DirectoryInfo(directoryOfItsOwn));
      return new DirectoryInfo(directoryOfItsOwn);
   }

   ///<summary>Deletes <paramref name="directory"/>, unless another piece of Compze's testing code in the process has already done so.<br/>
   /// As the process exits, nothing is left to report a failure to but standard error.</summary>
   static void DeleteAsTheProcessExits(DirectoryInfo directory)
   {
      //Handlers of ProcessExit run one after another, on one thread, so the first to run is the one that deletes.
      if(AppContext.GetData(DeletedAsTheProcessExited) is true) return;
      AppContext.SetData(DeletedAsTheProcessExited, true);

      if(!directory.Exists) return;
      try
      {
         directory.Delete(recursive: true);
      }
#pragma warning disable CA1031 // The process is exiting: standard error, where the test runner keeps it, is the only place left to report the failure.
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
