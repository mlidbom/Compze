using System.Diagnostics;
using System.Globalization;
using Compze.Internals.SystemCE.DiagnosticsCE;
using Serilog;

namespace Compze.Tests.Infrastructure.FileSystem;

///<summary>A directory of its own, under the temp folder, for the files of one specification, or of one specification's factory of<br/>
/// interprocess objects. Disposing it deletes it, with everything in it, so a test run leaves nothing behind.</summary>
///<remarks>A specification that keeps its files in a directory shared with other tests leaves behind what it doesn't delete itself, and<br/>
/// some of it can't be deleted file by file: deleting an interprocess object leaves its <c>{file}.signal</c>, by design, for whoever<br/>
/// deletes the object's folder. Shared folders under the temp folder piled up tens of thousands of such files that way.</remarks>
///<remarks>Every one is in <see cref="Root"/>, named after the process that made it. The first one a process makes deletes those whose<br/>
/// process has exited, as when a test run was killed, and never one whose process still runs. A file another process still holds,<br/>
/// as one that has just exited can for a moment, is waited out a while; one still held after that is named in the exception, with<br/>
/// the processes that hold it.</remarks>
public sealed class TemporaryDirectory : IDisposable
{
   ///<summary>Where every <see cref="TemporaryDirectory"/> is made.</summary>
   public static DirectoryInfo Root => TheRoot.Value;

   static readonly Lazy<DirectoryInfo> TheRoot = new(CreateTheRootDeletingWhatExitedProcessesLeftInIt);
   static readonly ProcessIdentity ThisProcess = ProcessIdentity.OfCurrentProcess;
   static readonly TimeSpan PatienceWithAFileStillHeld = TimeSpan.FromSeconds(10);
   static long _directoriesMade;

   ///<summary>Makes a new directory, under <see cref="Root"/>, that no other <see cref="TemporaryDirectory"/> uses.</summary>
   public TemporaryDirectory() => Directory = Root.CreateSubdirectory(NameOfANewDirectoryOfThisProcess());

   public DirectoryInfo Directory { get; }

   ///<summary>The file <paramref name="name"/> in this directory, which may not exist yet.</summary>
   public FileInfo File(string name) => new(Path.Combine(Directory.FullName, name));

   ///<summary>Deletes the directory, with everything in it, once whatever still holds one of its files lets go: see the remarks on<br/>
   /// <see cref="TemporaryDirectory"/>.</summary>
   public void Dispose()
   {
      var waiting = Stopwatch.StartNew();
      while(true)
      {
         try
         {
            Directory.Delete(recursive: true);
            return;
         }
         catch(Exception exception) when(HoldsAFileOpen(exception))
         {
            if(waiting.Elapsed > PatienceWithAFileStillHeld)
               //review: CA1065 objects to an exception thrown by Dispose, which can hide another thrown in the using's body. A directory a test leaves
               //   behind is a failure the run must report all the same, and only this exception names who holds the file. Specifications that dispose
               //   it with the specification class, as most do, have xUnit report it beside whatever failed in the test.
#pragma warning disable CA1065 // A directory that can't be deleted is a failure the test run reports: see the review comment above.
               throw new IOException($"""
                                      Couldn't delete the temporary directory {Directory.FullName} in {PatienceWithAFileStillHeld}: a process still holds one of its files.
                                      {ProcessesHoldingAFile.DescriptionOfWhoHoldsTheFilesIn(Directory)}
                                      """, exception);
#pragma warning restore CA1065
            Thread.Sleep(50);
         }
      }

      static bool HoldsAFileOpen(Exception exception) => exception is UnauthorizedAccessException or IOException { HResult: SharingViolation or LockViolation };
   }

   const int SharingViolation = unchecked((int)0x80070020);
   const int LockViolation = unchecked((int)0x80070021);

   static string NameOfANewDirectoryOfThisProcess() =>
      $"{ThisProcess.ProcessId}-{ThisProcess.StartTime.Ticks}-{Interlocked.Increment(ref _directoriesMade)}";

   ///<summary>The process that made <paramref name="directory"/>, as its name tells: null when the name tells none.</summary>
   static ProcessIdentity? MakerOf(DirectoryInfo directory) =>
      directory.Name.Split('-') is [var processId, var startTimeTicks, _]
      && int.TryParse(processId, CultureInfo.InvariantCulture, out var id)
      && long.TryParse(startTimeTicks, CultureInfo.InvariantCulture, out var ticks)
         ? new ProcessIdentity(id, new DateTime(ticks, DateTimeKind.Utc))
         : null;

   static DirectoryInfo CreateTheRootDeletingWhatExitedProcessesLeftInIt()
   {
      var root = System.IO.Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TemporaryDirectories"));
      foreach(var directory in root.EnumerateDirectories()
                                   .GroupBy(MakerOf)
                                   .Where(it => it.Key is not {} maker || !maker.IsCurrentlyRunning)
                                   .SelectMany(it => it))
         DeleteLeftByAnExitedProcess(directory, root);
      return root;
   }

   ///<summary>Deletes <paramref name="directory"/>, whose process has exited, after first adopting it: renaming it as one of this process's own.<br/>
   /// Of several processes that start at once and find it, only one can adopt it, and Windows refuses the rename while a file in it is open.</summary>
   static void DeleteLeftByAnExitedProcess(DirectoryInfo directory, DirectoryInfo root)
   {
      var adopted = new DirectoryInfo(Path.Combine(root.FullName, NameOfANewDirectoryOfThisProcess()));
      try
      {
         directory.MoveTo(adopted.FullName);
         adopted.Delete(recursive: true);
      }
#pragma warning disable CA1031 // Each directory on its own, reported: what can't be deleted now is left for a later run to delete, once this process has exited too.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         if(System.IO.Directory.Exists(directory.FullName)) //When it doesn't, another process that started at the same time adopted it first.
            Log.Warning(exception, "Left the temporary directory {Directory} of an exited process for a later test run to delete", directory.FullName);
      }
   }
}
