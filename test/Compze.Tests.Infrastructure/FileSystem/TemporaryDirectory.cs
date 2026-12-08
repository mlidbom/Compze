using System.Diagnostics;

namespace Compze.Tests.Infrastructure.FileSystem;

///<summary>A directory of its own, in the <see cref="TestProcessDirectory"/>, for the files of one specification, or of one specification's<br/>
/// factory of interprocess objects. Disposing it deletes it, with everything in it, and fails, naming who holds it, on a file still held.</summary>
///<remarks>A specification that keeps its files in a directory shared with other tests leaves behind what it doesn't delete itself, and<br/>
/// some of it can't be deleted file by file: deleting an interprocess object leaves its <c>{file}.signal</c>, by design, for whoever<br/>
/// deletes the object's folder. The test process deletes its <see cref="TestProcessDirectory"/> as it exits, but deleting each directory<br/>
/// as its specification ends keeps a long run's files few, and tells which specification left a file open.</remarks>
///<remarks>A file another process still holds, as one that has just exited can for a moment, is waited out a while; one still held after<br/>
/// that is named in the exception, with the processes that hold it.</remarks>
public sealed class TemporaryDirectory : IDisposable
{
   static readonly TimeSpan PatienceWithAFileStillHeld = TimeSpan.FromSeconds(10);

   ///<summary>Makes a new directory, in the <see cref="TestProcessDirectory"/>, that no other <see cref="TemporaryDirectory"/> uses.</summary>
   public TemporaryDirectory() => Directory = TestProcessDirectory.Subdirectory("TemporaryDirectories").CreateSubdirectory(Guid.NewGuid().ToString("N"));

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
#pragma warning disable CA1065 // rationale:violation-approved:Magnus-2026-12-05: a directory a test leaves behind is a failure the run must report, and only this exception names who holds the file. CA1065 objects that it can hide an exception thrown in a using's body: specifications that dispose it with the specification class, as most do, have xUnit report both.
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
}
