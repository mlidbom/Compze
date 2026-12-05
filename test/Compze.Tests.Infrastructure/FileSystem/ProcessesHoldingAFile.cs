using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Compze.Tests.Infrastructure.FileSystem;

///<summary>Which processes hold a file open, as Windows tells it: what a failure to delete a file "being used by another process" leaves<br/>
/// unsaid, though it is what the failure's cause turns on: whether it is this process, a child process that should have exited, or a<br/>
/// program outside the test run, such as a virus scanner.</summary>
static partial class ProcessesHoldingAFile
{
   ///<summary>Each file still in <paramref name="directory"/>, with the processes that hold it open.</summary>
   internal static string DescriptionOfWhoHoldsTheFilesIn(DirectoryInfo directory) =>
      string.Join(Environment.NewLine, directory.EnumerateFiles("*", SearchOption.AllDirectories)
                                                .Select(file => $"{file.FullName} is held by: {DescriptionOfWhoHolds(file)}"));

   static string DescriptionOfWhoHolds(FileInfo file)
   {
      if(!OperatingSystem.IsWindows()) return "(only Windows tells)";
      try
      {
         var processIds = ProcessIdsHolding(file);
         return processIds.Count == 0 ? "no process" : string.Join(", ", processIds.Select(DescriptionOfTheProcess));
      }
#pragma warning disable CA1031 // The description goes into the message of the failure it explains, which must not be lost to a failure to describe it.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         return $"(couldn't tell: {exception.Message})";
      }
   }

   static string DescriptionOfTheProcess(int processId)
   {
      if(processId == Environment.ProcessId) return $"{processId} (this process)";
      try
      {
         using var process = Process.GetProcessById(processId);
         return $"{processId} ({process.ProcessName})";
      }
      catch(ArgumentException) //Process.GetProcessById throws this if and only if no process with the id is running.
      {
         return $"{processId} (exited since)";
      }
   }

   ///<summary>The processes that hold <paramref name="file"/> open: NtQueryInformationFile's FileProcessIdsUsingFileInformation, which the<br/>
   /// Restart Manager is built on. Opening the file only to read its attributes is refused by no other holder's share mode.</summary>
   static IReadOnlyList<int> ProcessIdsHolding(FileInfo file)
   {
      using var handle = CreateFile(file.FullName, FileReadAttributes, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, FileMode.Open, FileFlagBackupSemantics, IntPtr.Zero);
      if(handle.IsInvalid) throw new IOException($"Couldn't open {file.FullName} to ask who holds it", Marshal.GetHRForLastWin32Error());

      var information = new byte[64 * 1024];
      var status = NtQueryInformationFile(handle, out _, information, information.Length, FileProcessIdsUsingFileInformation);
      if(status != 0) throw new IOException($"NtQueryInformationFile failed with NTSTATUS 0x{status:X8} asking who holds {file.FullName}");

      var count = MemoryMarshal.Read<int>(information);
      var processIds = MemoryMarshal.Cast<byte, nuint>(information.AsSpan(IntPtr.Size))[..count];
      return [..processIds.ToArray().Select(it => (int)it)];
   }

   const uint FileReadAttributes = 0x80;
   const uint FileFlagBackupSemantics = 0x02000000;
   const int FileProcessIdsUsingFileInformation = 47;

   [StructLayout(LayoutKind.Sequential)]
   struct IoStatusBlock
   {
      public IntPtr Status;
      public UIntPtr Information;
   }

   [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   private static partial SafeFileHandle CreateFile(string fileName, uint desiredAccess, FileShare shareMode, IntPtr securityAttributes, FileMode creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

   [LibraryImport("ntdll.dll")]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   private static partial int NtQueryInformationFile(SafeFileHandle fileHandle, out IoStatusBlock ioStatusBlock, [Out] byte[] fileInformation, int length, int fileInformationClass);
}
