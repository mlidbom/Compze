// Compiled by C-Measure-Command with Add-Type: see Get-JobMeasuredCommandType there.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace CompzeDevScripts
{
    /// <summary>What <see cref="JobMeasuredCommand.Run"/> measured of one run of a command line.</summary>
    public sealed class CommandMeasurement
    {
        public double ElapsedSeconds { get; set; }

        /// <summary>
        /// The processor time of the command's work: that of every process in its <see cref="Job"/>, those that exited
        /// before it ended included, and <see cref="CompilerServerProcessorSeconds"/>.
        /// </summary>
        public double CommandProcessorSeconds { get; set; }

        /// <summary>The processor time that the <see cref="CompilerServersOutsideAJob"/> used during the run.</summary>
        public double CompilerServerProcessorSeconds { get; set; }

        /// <summary>
        /// The processor time the rest of the machine used during the run: the whole machine's, less
        /// <see cref="CommandProcessorSeconds"/>.<br/>
        /// So it also holds the kernel's own work, such as the network's.
        /// </summary>
        public double OtherProcessorSeconds { get; set; }

        /// <summary>
        /// The most memory the processes in the command's <see cref="Job"/> had committed at once: their private memory, as
        /// Windows counts it against the commit limit.
        /// </summary>
        public long PeakJobMemoryBytes { get; set; }

        /// <summary>The most memory any one process in the command's <see cref="Job"/> had committed.</summary>
        public long PeakProcessMemoryBytes { get; set; }

        public uint ExitCode { get; set; }
    }

    /// <summary>
    /// Runs a command line in a <see cref="Job"/> of its own, and measures its wall time, the processor time of its work,
    /// and the processor time the rest of the machine used meanwhile.
    /// </summary>
    public static class JobMeasuredCommand
    {
        const double SecondsPerTick = 1e-7;

        public static CommandMeasurement Run(string commandLine, string workingDirectory)
        {
            using var job = new Job();
            using var compilerServersOutsideTheJob = new CompilerServersOutsideAJob(job);
            var machineBusyTicksAtTheStart = MachineBusyTicks();
            var stopwatch = Stopwatch.StartNew();
            var exitCode = job.Run(commandLine, workingDirectory);
            stopwatch.Stop();
            var machineBusyTicks = MachineBusyTicks() - machineBusyTicksAtTheStart;
            var compilerServerTicks = compilerServersOutsideTheJob.ProcessorTicksSinceTheStart();
            var commandTicks = job.ProcessorTicks() + compilerServerTicks;
            var memory = job.PeakMemory();
            return new CommandMeasurement
            {
                ElapsedSeconds = stopwatch.Elapsed.TotalSeconds,
                CommandProcessorSeconds = commandTicks * SecondsPerTick,
                CompilerServerProcessorSeconds = compilerServerTicks * SecondsPerTick,
                OtherProcessorSeconds = (machineBusyTicks - commandTicks) * SecondsPerTick,
                PeakJobMemoryBytes = (long)memory.PeakJobMemoryUsed,
                PeakProcessMemoryBytes = (long)memory.PeakProcessMemoryUsed,
                ExitCode = exitCode
            };
        }

        /// <summary>The processor time all the machine's logical processors have spent busy since it started.</summary>
        static long MachineBusyTicks()
        {
            if (!Kernel32.GetSystemTimes(out var idle, out var kernel, out var user)) throw new Win32Exception();
            return kernel - idle + user; //GetSystemTimes' kernel time includes the idle time.
        }
    }

    /// <summary>
    /// A Windows job object: a group of processes that every process they start joins, whose processor time Windows
    /// counts together, that of the processes that have exited included.
    /// </summary>
    sealed class Job : IDisposable
    {
        const uint CreateSuspended = 0x4;
        const uint CreateNoWindow = 0x08000000;
        const uint Infinite = 0xFFFFFFFF;
        const int JobObjectBasicAccountingInformationClass = 1;
        const int JobObjectExtendedLimitInformationClass = 9;

        readonly IntPtr _handle;

        public Job()
        {
            _handle = Kernel32.CreateJobObject(IntPtr.Zero, null);
            if (_handle == IntPtr.Zero) throw new Win32Exception();
        }

        /// <summary>Runs <paramref name="commandLine"/> in this job, and waits for it to end: its exit code.</summary>
        /// <remarks>The process starts suspended, so that whatever it starts is started in the job.</remarks>
        public uint Run(string commandLine, string workingDirectory)
        {
            var startupInfo = new Kernel32.StartupInfo { cb = Marshal.SizeOf<Kernel32.StartupInfo>() };
            if (!Kernel32.CreateProcess(null, new StringBuilder(commandLine), IntPtr.Zero, IntPtr.Zero, false, CreateSuspended | CreateNoWindow, IntPtr.Zero, workingDirectory, ref startupInfo, out var process))
                throw new Win32Exception();
            try
            {
                if (!Kernel32.AssignProcessToJobObject(_handle, process.hProcess)) throw new Win32Exception();
                Kernel32.ResumeThread(process.hThread);
                Kernel32.WaitForSingleObject(process.hProcess, Infinite);
                Kernel32.GetExitCodeProcess(process.hProcess, out var exitCode);
                return exitCode;
            }
            finally
            {
                Kernel32.CloseHandle(process.hThread);
                Kernel32.CloseHandle(process.hProcess);
            }
        }

        /// <summary>The processor time of every process that has been in this job.</summary>
        public long ProcessorTicks()
        {
            if (!Kernel32.QueryInformationJobObject(_handle, JobObjectBasicAccountingInformationClass, out Kernel32.JobAccounting accounting, Marshal.SizeOf<Kernel32.JobAccounting>(), IntPtr.Zero))
                throw new Win32Exception();
            return accounting.TotalUserTime + accounting.TotalKernelTime;
        }

        /// <summary>
        /// The most memory the processes in this job have committed: all of them at once, and any one of them. Windows
        /// tracks both for every job, with or without a limit on its memory.
        /// </summary>
        public Kernel32.JobExtendedLimits PeakMemory()
        {
            if (!Kernel32.QueryInformationJobObject(_handle, JobObjectExtendedLimitInformationClass, out Kernel32.JobExtendedLimits limits, Marshal.SizeOf<Kernel32.JobExtendedLimits>(), IntPtr.Zero))
                throw new Win32Exception();
            return limits;
        }

        public bool Contains(WatchedProcess process)
        {
            if (!Kernel32.IsProcessInJob(process.Handle, _handle, out var isInTheJob)) throw new Win32Exception();
            return isInTheJob;
        }

        public void Dispose() => Kernel32.CloseHandle(_handle);
    }

    /// <summary>
    /// The compiler servers that run outside a <see cref="Job"/>: what they compile while the job's command runs is
    /// counted as the command's work.
    /// </summary>
    /// <remarks>
    /// A build compiles in a compiler server, VBCSCompiler, rather than in a process of its own. The first build to need
    /// one starts it, and it then compiles for every build of the same SDK and user, until it has been idle for minutes.
    /// So a build that finds one running compiles outside its own job.<br/>
    /// A server started in the job is counted with the job. One started during the run outside it, by another build, is
    /// counted here, as one running at the start is.
    /// </remarks>
    /// <remarks>
    /// A server compiles for any build that uses it, so what another build compiles in it during the run counts as the
    /// command's work too, not as the rest of the machine's.
    /// </remarks>
    sealed class CompilerServersOutsideAJob : IDisposable
    {
        const string CompilerServerProcessName = "VBCSCompiler";

        readonly Job _job;
        readonly Dictionary<int, WatchedProcess> _runningAtTheStart;

        public CompilerServersOutsideAJob(Job job)
        {
            _job = job;
            _runningAtTheStart = RunningServerIds().ToDictionary(id => id, WatchedProcess.FromNow);
        }

        /// <summary>
        /// The processor time that the compiler servers outside the job have used since this was created: those running
        /// then, those that have exited since included, and those started outside the job since.
        /// </summary>
        public long ProcessorTicksSinceTheStart()
        {
            var startedSince = RunningServerIds().Where(id => !_runningAtTheStart.ContainsKey(id)).Select(WatchedProcess.FromItsStart).ToList();
            try
            {
                return _runningAtTheStart.Values.Sum(it => it.ProcessorTicksSinceTheStart())
                     + startedSince.Where(it => !_job.Contains(it)).Sum(it => it.ProcessorTicksSinceTheStart());
            }
            finally
            {
                startedSince.ForEach(it => it.Dispose());
            }
        }

        static int[] RunningServerIds()
        {
            var servers = Process.GetProcessesByName(CompilerServerProcessName);
            try
            {
                return servers.Select(it => it.Id).ToArray();
            }
            finally
            {
                foreach (var server in servers) server.Dispose();
            }
        }

        public void Dispose()
        {
            foreach (var server in _runningAtTheStart.Values) server.Dispose();
        }
    }

    /// <summary>
    /// A process whose processor time is counted from a given moment.<br/>
    /// Its handle remains open, so that its processor time can still be read after it has exited, and so that Windows gives no
    /// other process its id meanwhile.
    /// </summary>
    sealed class WatchedProcess : IDisposable
    {
        const uint ProcessQueryLimitedInformation = 0x1000;

        readonly long _processorTicksAtTheStart;

        public SafeProcessHandle Handle { get; }

        WatchedProcess(int processId, bool countFromNow)
        {
            Handle = Kernel32.OpenProcess(ProcessQueryLimitedInformation, false, processId);
            if (Handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), $"Opening process {processId}");
            _processorTicksAtTheStart = countFromNow ? ProcessorTicks() : 0;
        }

        public static WatchedProcess FromNow(int processId) => new WatchedProcess(processId, countFromNow: true);

        public static WatchedProcess FromItsStart(int processId) => new WatchedProcess(processId, countFromNow: false);

        public long ProcessorTicksSinceTheStart() => ProcessorTicks() - _processorTicksAtTheStart;

        long ProcessorTicks()
        {
            if (!Kernel32.GetProcessTimes(Handle, out _, out _, out var kernel, out var user)) throw new Win32Exception();
            return kernel + user;
        }

        public void Dispose() => Handle.Dispose();
    }

    static class Kernel32
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct StartupInfo
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ProcessInformation
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct JobAccounting
        {
            public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime;
            public int TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
        }

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateJobObject(IntPtr securityAttributes, string name);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION, which holds the peaks of a job's memory beside its limits.</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct JobExtendedLimits
        {
            public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
            public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
        }

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool QueryInformationJobObject(IntPtr job, int informationClass, out JobAccounting information, int length, IntPtr returnLength);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool QueryInformationJobObject(IntPtr job, int informationClass, out JobExtendedLimits information, int length, IntPtr returnLength);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool IsProcessInJob(SafeProcessHandle process, IntPtr job, out bool result);

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CreateProcess(string applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfo startupInfo, out ProcessInformation processInformation);

        [DllImport("kernel32", SetLastError = true)]
        public static extern SafeProcessHandle OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetProcessTimes(SafeProcessHandle process, out long creationTime, out long exitTime, out long kernelTime, out long userTime);

        [DllImport("kernel32", SetLastError = true)]
        public static extern uint ResumeThread(IntPtr thread);

        [DllImport("kernel32", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);
    }
}
