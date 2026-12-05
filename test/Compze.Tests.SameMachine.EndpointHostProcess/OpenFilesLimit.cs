using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>The limit Linux puts on how many files a process may have open at once, which counts its sockets too: a connection<br/>
/// accepted when the limit has been reached fails to be accepted. The operating system's name for the limit is<br/>
/// <c>RLIMIT_NOFILE</c>.</summary>
[SupportedOSPlatform("linux")]
static partial class OpenFilesLimit
{
   const int OpenFilesResource = 7; //RLIMIT_NOFILE, on Linux.

   ///<summary>Lowers this process's limit so that it can open at least <paramref name="howMany"/> more files than it has open<br/>
   /// now, and at most as many more again as it has open now.</summary>
   ///<remarks>The limit is on the number the operating system gives a file, the lowest one free. Files open now that have a<br/>
   /// number above the new limit leave as many more free numbers below it.</remarks>
   internal static void LowerToAllowOnly(int howMany)
   {
      var openNow = Directory.GetFiles("/proc/self/fd").Length;
      ThrowOnFailure(GetResourceLimit(OpenFilesResource, out var limit));
      limit.Current = (ulong)(openNow + howMany);
      ThrowOnFailure(SetResourceLimit(OpenFilesResource, limit));
   }

   static void ThrowOnFailure(int result)
   {
      if(result != 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
   }

   ///<summary>A limit on a resource, as Linux's <c>getrlimit</c> and <c>setrlimit</c> pass it: the limit that holds, and the<br/>
   /// highest a process without privileges may raise it to.</summary>
   [StructLayout(LayoutKind.Sequential)]
   struct ResourceLimit
   {
      internal ulong Current;
      internal ulong Maximum;
   }

   ///<summary>Linux's <c>getrlimit</c>, from the system's C library, never from a library of that name in this program's folder.</summary>
   [LibraryImport("libc", EntryPoint = "getrlimit", SetLastError = true)]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   private static partial int GetResourceLimit(int resource, out ResourceLimit limit);

   ///<summary>Linux's <c>setrlimit</c>, from the system's C library, never from a library of that name in this program's folder.</summary>
   [LibraryImport("libc", EntryPoint = "setrlimit", SetLastError = true)]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   private static partial int SetResourceLimit(int resource, in ResourceLimit limit);
}
