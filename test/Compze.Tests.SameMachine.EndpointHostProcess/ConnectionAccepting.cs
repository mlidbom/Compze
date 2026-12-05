using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>Accepting connections, as the operating system lets this process do it: on Linux the process can forbid itself to<br/>
/// accept any more, so that every attempt fails as it does when the system's firewall forbids the connection. A server's<br/>
/// failure to accept can then be specified from outside it.</summary>
///<remarks>It is done with a seccomp filter: a small program that Linux runs at every system call of the process's threads,<br/>
/// which here fails the two system calls that accept a connection, <c>accept</c> and <c>accept4</c>, with <c>EPERM</c>, and lets<br/>
/// every other through. Nothing else of the process changes, its runtime included. A process can't remove such a filter, so<br/>
/// it forbids accepting until the process ends.</remarks>
[SupportedOSPlatform("linux")]
static unsafe partial class ConnectionAccepting
{
   ///<summary>Forbids every thread of this process, those it starts later included, to accept any more connections.</summary>
   internal static void ForbidInThisProcess()
   {
      var systemCalls = SystemCallsOfThisArchitecture.Get();
      ThrowOnFailure(SetProcessControl(KeepThreadsFromGainingPrivileges, 1, 0, 0, 0));

      ReadOnlySpan<FilterInstruction> failAcceptingWithEperm =
      [
         FilterInstruction.LoadArchitecture(),
         FilterInstruction.UnlessEqualSkip(systemCalls.ArchitectureNumber, instructions: 3),
         FilterInstruction.LoadSystemCallNumber(),
         FilterInstruction.IfEqualSkip(systemCalls.Accept, instructions: 2),
         FilterInstruction.IfEqualSkip(systemCalls.Accept4, instructions: 1),
         FilterInstruction.Return(LetTheSystemCallThrough),
         FilterInstruction.Return(FailTheSystemCallWithEperm)
      ];

      fixed(FilterInstruction* instructions = failAcceptingWithEperm)
      {
         var filter = new Filter { InstructionCount = (ushort)failAcceptingWithEperm.Length, Instructions = instructions };
         ThrowOnFailure((int)SystemCall(systemCalls.Seccomp, SetFilterMode, SynchronizeEveryThread, &filter));
      }
   }

   ///<summary><c>PR_SET_NO_NEW_PRIVS</c>: a process without privileges may filter its system calls only once it has given up gaining any.</summary>
   const int KeepThreadsFromGainingPrivileges = 38;

   ///<summary><c>SECCOMP_SET_MODE_FILTER</c>: what the <c>seccomp</c> system call is to do, add a filter.</summary>
   const nint SetFilterMode = 1;

   ///<summary><c>SECCOMP_FILTER_FLAG_TSYNC</c>: the filter applies to every thread of the process, not only to the calling one.</summary>
   const nint SynchronizeEveryThread = 1;

   ///<summary><c>SECCOMP_RET_ALLOW</c></summary>
   const uint LetTheSystemCallThrough = 0x7fff_0000;

   ///<summary><c>SECCOMP_RET_ERRNO</c> with <c>EPERM</c>, which <c>accept</c> fails with when firewall rules forbid the connection.</summary>
   const uint FailTheSystemCallWithEperm = 0x0005_0000 | 1;

   static void ThrowOnFailure(int result)
   {
      if(result != 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
   }

   ///<summary>What the filter needs to know of the processor architecture the process runs on: the number Linux identifies it<br/>
   /// by in a filter, and the numbers of the system calls involved, which differ between architectures.</summary>
   sealed class SystemCallsOfThisArchitecture
   {
      internal uint ArchitectureNumber { get; private init; }
      internal uint Accept { get; private init; }
      internal uint Accept4 { get; private init; }
      internal nint Seccomp { get; private init; }

      internal static SystemCallsOfThisArchitecture Get() => RuntimeInformation.ProcessArchitecture switch
      {
         Architecture.X64 => new SystemCallsOfThisArchitecture { ArchitectureNumber = 0xC000_003E, Accept = 43, Accept4 = 288, Seccomp = 317 },
         Architecture.Arm64 => new SystemCallsOfThisArchitecture { ArchitectureNumber = 0xC000_00B7, Accept = 202, Accept4 = 242, Seccomp = 277 },
         var other => throw new PlatformNotSupportedException($"Forbidding accepting knows the system call numbers of x64 and Arm64, not of {other}.")
      };
   }

   ///<summary>One instruction of the filter, as Linux reads it: a classic BPF instruction (<c>struct sock_filter</c>). One that<br/>
   /// skips instructions jumps forward past that many after it.</summary>
   [StructLayout(LayoutKind.Sequential)]
   readonly struct FilterInstruction
   {
      ///<summary><c>BPF_LD | BPF_W | BPF_ABS</c>: loads 4 bytes of the system call's description (<c>struct seccomp_data</c>).</summary>
      const ushort LoadWordAtOffset = 0x20;

      ///<summary><c>BPF_JMP | BPF_JEQ | BPF_K</c></summary>
      const ushort JumpIfEqual = 0x15;

      ///<summary><c>BPF_RET | BPF_K</c></summary>
      const ushort ReturnValue = 0x06;

      const uint OffsetOfTheSystemCallNumber = 0;
      const uint OffsetOfTheArchitecture = 4;

      readonly ushort _code;
      readonly byte _jumpIfTrue;
      readonly byte _jumpIfFalse;
      readonly uint _value;

      FilterInstruction(ushort code, byte jumpIfTrue, byte jumpIfFalse, uint value)
      {
         _code = code;
         _jumpIfTrue = jumpIfTrue;
         _jumpIfFalse = jumpIfFalse;
         _value = value;
      }

      internal static FilterInstruction LoadArchitecture() => new(LoadWordAtOffset, 0, 0, OffsetOfTheArchitecture);
      internal static FilterInstruction LoadSystemCallNumber() => new(LoadWordAtOffset, 0, 0, OffsetOfTheSystemCallNumber);
      internal static FilterInstruction UnlessEqualSkip(uint value, byte instructions) => new(JumpIfEqual, 0, instructions, value);
      internal static FilterInstruction IfEqualSkip(uint value, byte instructions) => new(JumpIfEqual, instructions, 0, value);
      internal static FilterInstruction Return(uint action) => new(ReturnValue, 0, 0, action);
   }

   ///<summary>The filter, as the <c>seccomp</c> system call takes it: <c>struct sock_fprog</c>.</summary>
   [StructLayout(LayoutKind.Sequential)]
   struct Filter
   {
      internal ushort InstructionCount;
      internal FilterInstruction* Instructions;
   }

   ///<summary>Linux's <c>prctl</c>, from the system's C library, never from a library of that name in this program's folder.</summary>
   [LibraryImport("libc", EntryPoint = "prctl", SetLastError = true)]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   private static partial int SetProcessControl(int option, nuint argument2, nuint argument3, nuint argument4, nuint argument5);

   ///<summary>Linux's <c>syscall</c>, which makes the system call <paramref name="number"/>: here <c>seccomp</c>, which the C library<br/>
   /// has no function of its own for. From the system's C library, never from a library of that name in this program's folder.</summary>
   [LibraryImport("libc", EntryPoint = "syscall", SetLastError = true)]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   private static partial nint SystemCall(nint number, nint operation, nint flags, Filter* filter);
}
