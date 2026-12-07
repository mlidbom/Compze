using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Compze.Internals.SystemCE._private;

static partial class PhysicalProcessorCores
{
   ///<summary>The physical cores as Windows tells them: GetLogicalProcessorInformationEx lists each core, with the logical processors, its<br/>
   /// hardware threads, that it holds.</summary>
   [SupportedOSPlatform("windows")]
   static partial class OnWindows
   {
      const int RelationProcessorCore = 0;
      const int ErrorInsufficientBuffer = 122;

      ///<summary>Where a <c>PROCESSOR_RELATIONSHIP</c> keeps its <c>GroupCount</c> and its <c>GroupMask</c> array, from the start of the<br/>
      /// <c>SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX</c> that holds it: after its relationship and size, four bytes each, and its flags,<br/>
      /// efficiency class and 20 reserved bytes.</summary>
      const int GroupCountOffset = 30;
      const int GroupMaskOffset = 32;

      ///<summary>A <c>GROUP_AFFINITY</c>: its mask, a pointer's size, then its group and three reserved words.</summary>
      static readonly int GroupAffinitySize = IntPtr.Size + 8;

      ///<summary>The cores with a logical processor in the process's affinity mask. Every core, on a machine with more than one processor<br/>
      /// group, where one mask can't tell the process's processors.</summary>
      internal static int CoresTheProcessMayRunOn()
      {
         var cores = Cores();
         if(cores.Any(core => core.Any(it => it.Group != 0))) return cores.Count;
         var affinity = TheProcessesAffinityMask();
         return cores.Count(core => core.Any(it => (it.Mask & affinity) != 0));
      }

      static ulong TheProcessesAffinityMask()
      {
         using var process = Process.GetCurrentProcess();
         return (ulong)(nint)process.ProcessorAffinity;
      }

      ///<summary>Each core, by the processor groups its logical processors are in, with the mask of them in each group.</summary>
      static IReadOnlyList<IReadOnlyList<GroupAffinity>> Cores()
      {
         var information = ProcessorCoreInformation();
         var cores = new List<IReadOnlyList<GroupAffinity>>();
         for(var offset = 0; offset < information.Length; offset += BinaryPrimitives.ReadInt32LittleEndian(information.AsSpan(offset + 4)))
         {
            var groupCount = BinaryPrimitives.ReadUInt16LittleEndian(information.AsSpan(offset + GroupCountOffset));
            cores.Add([..Enumerable.Range(0, groupCount).Select(index => GroupAffinity.At(information.AsSpan(offset + GroupMaskOffset + index * GroupAffinitySize)))]);
         }

         return cores;
      }

      ///<summary>What GetLogicalProcessorInformationEx gives for <see cref="RelationProcessorCore"/>: a <c>SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX</c><br/>
      /// for each core, one after the other, each of the size it states.</summary>
      static unsafe byte[] ProcessorCoreInformation()
      {
         uint length = 0;
         if(GetLogicalProcessorInformationEx(RelationProcessorCore, null, ref length) || Marshal.GetLastPInvokeError() != ErrorInsufficientBuffer) throw new Win32Exception();
         var information = new byte[length];
         fixed(byte* buffer = information)
            if(!GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, ref length)) throw new Win32Exception();
         return information;
      }

      [LibraryImport("kernel32.dll", SetLastError = true)]
      [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
      [return: MarshalAs(UnmanagedType.Bool)]
      private static unsafe partial bool GetLogicalProcessorInformationEx(int relationshipType, byte* buffer, ref uint returnedLength);

      ///<summary>A <c>GROUP_AFFINITY</c>: a processor group, and the mask of the logical processors in it.</summary>
      sealed class GroupAffinity
      {
         GroupAffinity(ulong mask, ushort group)
         {
            Mask = mask;
            Group = group;
         }

         internal ulong Mask { get; }

         internal ushort Group { get; }

         internal static GroupAffinity At(ReadOnlySpan<byte> groupAffinity) =>
            new(IntPtr.Size == 8 ? BinaryPrimitives.ReadUInt64LittleEndian(groupAffinity) : BinaryPrimitives.ReadUInt32LittleEndian(groupAffinity),
                BinaryPrimitives.ReadUInt16LittleEndian(groupAffinity[IntPtr.Size..]));
      }
   }
}
