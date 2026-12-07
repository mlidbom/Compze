using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Compze.Internals.SystemCE._private;

static partial class PhysicalProcessorCores
{
   ///<summary>The physical cores as macOS tells them: the sysctl <c>hw.physicalcpu</c>. macOS has no affinity of a process to processors.</summary>
   [SupportedOSPlatform("macos")]
   static partial class OnMacOS
   {
      internal static unsafe int PhysicalCores()
      {
         int cores;
         nuint length = sizeof(int);
         if(sysctlbyname("hw.physicalcpu", &cores, &length, null, 0) != 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
         return cores;
      }

      [LibraryImport("libc", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
      [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
      private static unsafe partial int sysctlbyname(string name, int* value, nuint* length, void* newValue, nuint newLength);
   }
}
