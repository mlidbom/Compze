# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Get-ServerGcThreads {
    <#
    .SYNOPSIS
    How many server GC threads each running process has: none in a process on workstation GC

    .DESCRIPTION
    Determines, from outside a .NET process, which garbage collector it runs: .NET names each thread of its server GC
    ".NET Server GC", and a process on workstation GC has none. Such as to check that the test processes run on the GC
    their runtimeconfig.json, or an environment variable such as DOTNET_gcServer, chooses.

    It reads each thread's description, which .NET sets as it names a thread. A process that exits while it is read is
    left out.

    .PARAMETER Name
    The names of the processes to read, as Get-Process takes them, wildcards included

    .OUTPUTS
    PSCustomObject for each process, with properties:
    - Name, Id: the process's
    - ServerGcThreads: how many of its threads are named ".NET Server GC"

    .EXAMPLE
    C-Get-ServerGcThreads -Name 'Compze.*', 'testhost*'
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory)]
        [string[]]$Name
    )

    $threadDescriptions = Get-ThreadDescriptionsType
    foreach ($process in Get-Process -Name $Name -ErrorAction Ignore) {
        try {
            $threadIds = @($process.Threads.Id)
        } catch [InvalidOperationException] {
            continue # The process exited after Get-Process listed it.
        }
        [pscustomobject]@{
            Name            = $process.ProcessName
            Id              = $process.Id
            ServerGcThreads = @($threadIds | Where-Object { $threadDescriptions::Of($_) -eq '.NET Server GC' }).Count
        }
    }
}

function Get-ThreadDescriptionsType {
    $typeName = 'CompzeDevScripts.ThreadDescriptions'
    if (-not ($typeName -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace CompzeDevScripts
{
    /// <summary>The thread descriptions Windows stores, which .NET sets as it names a thread.</summary>
    public static class ThreadDescriptions
    {
        const uint ThreadQueryLimitedInformation = 0x0800;

        /// <summary>The description of the thread, empty when it has none, or null when it can't be read, as when it has exited.</summary>
        public static string Of(int threadId)
        {
            var thread = OpenThread(ThreadQueryLimitedInformation, false, (uint)threadId);
            if (thread == IntPtr.Zero) return null;
            try
            {
                if (GetThreadDescription(thread, out var description) < 0) return null;
                try { return Marshal.PtrToStringUni(description); }
                finally { LocalFree(description); }
            }
            finally { CloseHandle(thread); }
        }

        [DllImport("kernel32", SetLastError = true)]
        static extern IntPtr OpenThread(uint desiredAccess, bool inheritHandle, uint threadId);

        [DllImport("kernel32")]
        static extern int GetThreadDescription(IntPtr thread, out IntPtr description);

        [DllImport("kernel32")]
        static extern IntPtr LocalFree(IntPtr memory);

        [DllImport("kernel32")]
        static extern bool CloseHandle(IntPtr handle);
    }
}
'@
    }
    $typeName -as [type]
}
