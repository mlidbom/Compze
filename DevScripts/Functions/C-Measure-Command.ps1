# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Measure-Command {
    <#
    .SYNOPSIS
    Runs a command line and measures its wall time, the processor time and the peak memory of its work, and the processor time the rest of the machine used meanwhile

    .DESCRIPTION
    For timing on a machine that other work shares, such as other sessions' builds and test runs: a run during which the
    rest of the machine used more than a little processor time was disturbed, and is to be repeated.

    The command line runs under cmd.exe /c, in a Windows job object of its own, with its output written to OutputPath. What
    counts as the command's processor time:
    - every process in the job, which every process the command starts joins, those that exit before it ends included;
    - the compiler servers outside the job, during the run. A build compiles in the compiler server, VBCSCompiler, which
      the first build to need one starts, and which then compiles for every build of the same SDK until it has been idle
      for minutes. So a build that finds one running compiles outside its job. One consequence: what another build
      compiles in the same server meanwhile counts as the command's too, and doesn't make the run disturbed.
    The machine's processor time comes from GetSystemTimes. What the rest of the machine used is the difference, so it also
    holds the kernel's own work, such as the network's.

    MSBuild's node reuse is turned off for the command, so that a dotnet build or test neither borrows the nodes of another
    build, whose time would count as the rest of the machine's, nor leaves nodes of its own behind for others to use: its
    nodes start in the job and end with the build.

    The Microsoft Store's pwsh, the one on Magnus's machines, escapes the job: Windows starts it outside the job, by its
    alias and by its path alike, so its processor time and that of every command it starts would count as the rest of the
    machine's. C-Measure-Command rejects a command line that starts it. Time dotnet, or what a script would run, straight
    from the command line instead. A command line that starts pwsh only through a script it runs isn't caught.

    .PARAMETER CommandLine
    The command line to run, as cmd.exe /c runs it

    .PARAMETER OutputPath
    The file the command's standard output and standard error are written to. Write it to a folder that antivirus leaves
    alone, such as one under C:\Dev on Magnus's machine: scanning the output as it is written slows the command, and %TEMP%
    is scanned.

    .PARAMETER WorkingDirectory
    The directory the command runs in. The current location if left out.

    .OUTPUTS
    PSCustomObject with properties:
    - ElapsedSeconds: the wall time
    - CommandProcessorSeconds: the processor time of the command's work, as the description says
    - CompilerServerProcessorSeconds: the part of CommandProcessorSeconds that the compiler servers outside the job used
    - OtherProcessorSeconds: the processor time the rest of the machine used meanwhile
    - OtherAverageCoresBusy: OtherProcessorSeconds divided by ElapsedSeconds: how many cores the rest of the machine kept busy, on average
    - PeakJobMemoryMegabytes: the most memory the command's processes had committed at once, all of them together: their
      private memory, as Windows counts it against the commit limit. The compiler servers outside the job aren't counted
    - PeakProcessMemoryMegabytes: the most memory any one of the command's processes had committed
    - LogicalProcessors: the machine's logical processors
    - ExitCode: the command's exit code

    .EXAMPLE
    C-Measure-Command -CommandLine 'dotnet test test\Compze.Tests.Integration --no-build' -OutputPath C:\Dev\measurements\run.log
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory)]
        [string]$CommandLine,

        [Parameter(Mandatory)]
        [string]$OutputPath,

        [string]$WorkingDirectory = (Get-Location).ProviderPath
    )

    Assert-CommandStartsNoStorePwsh $CommandLine
    $jobMeasuredCommand = Get-JobMeasuredCommandType

    $outputFullPath = [IO.Path]::GetFullPath($OutputPath, $WorkingDirectory)
    $previousNodeReuseSetting = $env:MSBUILDDISABLENODEREUSE
    $env:MSBUILDDISABLENODEREUSE = '1'
    try {
        $measurement = $jobMeasuredCommand::Run("cmd.exe /c `"$CommandLine > `"$outputFullPath`" 2>&1`"", $WorkingDirectory)
    }
    finally {
        $env:MSBUILDDISABLENODEREUSE = $previousNodeReuseSetting
    }

    [pscustomobject]@{
        ElapsedSeconds                 = [math]::Round($measurement.ElapsedSeconds, 1)
        CommandProcessorSeconds        = [math]::Round($measurement.CommandProcessorSeconds, 1)
        CompilerServerProcessorSeconds = [math]::Round($measurement.CompilerServerProcessorSeconds, 1)
        OtherProcessorSeconds          = [math]::Round($measurement.OtherProcessorSeconds, 1)
        OtherAverageCoresBusy          = [math]::Round($measurement.OtherProcessorSeconds / $measurement.ElapsedSeconds, 2)
        PeakJobMemoryMegabytes         = [math]::Round($measurement.PeakJobMemoryBytes / 1MB)
        PeakProcessMemoryMegabytes     = [math]::Round($measurement.PeakProcessMemoryBytes / 1MB)
        LogicalProcessors              = [Environment]::ProcessorCount
        ExitCode                       = $measurement.ExitCode
    }
}

function Assert-CommandStartsNoStorePwsh([string]$CommandLine) {
    $pwsh = (Get-Command pwsh -CommandType Application -ErrorAction Ignore | Select-Object -First 1).Source
    if ($pwsh -like '*\WindowsApps\*' -and $CommandLine -match '(^|[\s"''&|(\\/])pwsh(\.exe)?([\s"'']|$)') {
        throw "The command line starts pwsh, which here is the Microsoft Store's: Windows starts it outside the job, so its processor time, and that of every command it starts, would count as the rest of the machine's. Time dotnet, or what the script would run, straight from the command line."
    }
}

function Get-JobMeasuredCommandType {
    # .NET can't unload a compiled type, so a session that compiled an earlier version of Internals\JobMeasuredCommand.cs
    # retains it. Each version is compiled into a namespace named for its hash, so that a session gets the current one.
    $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Internals\JobMeasuredCommand.cs'))
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($source))).Substring(0, 16)
    $typeName = "CompzeDevScriptsVersion$hash.CompzeDevScripts.JobMeasuredCommand"
    if (-not ($typeName -as [type])) { Add-Type -TypeDefinition "namespace CompzeDevScriptsVersion$hash {`n$source`n}" }
    $typeName -as [type]
}
