# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Compare-Commands {
    <#
    .SYNOPSIS
    Compares how long command lines take, counting only the runs that the rest of the machine left undisturbed

    .DESCRIPTION
    For comparing two versions of something slow, such as a no-op build on main and on a branch, on a machine that other
    work shares. It runs the command lines in turn, each with C-Measure-Command, until each has the given number of
    undisturbed runs: runs during which the rest of the machine kept no more than MaxOtherCoresBusy cores busy on average.
    What the compiler server compiles during a run counts as the command's work, not the rest of the machine's: see
    C-Measure-Command's help. A disturbed run is reported and run again. Before each run it waits until the machine is that quiet, so that it neither
    wastes runs nor adds to the load of a busy machine.

    Each run's output goes to a file in OutputDirectory. Write it to a folder that antivirus leaves alone, such as one
    under C:\Dev on Magnus's machine: scanning the output as it is written slows the command, and %TEMP% is scanned.

    .PARAMETER CommandLines
    The command lines to compare, by name: a hashtable such as @{ main = 'cd /d C:\Dev\A && dotnet build'; branch = '...' }.
    Each runs under cmd.exe /c, as C-Measure-Command runs it. They run in the order of their names.

    .PARAMETER OutputDirectory
    The folder each run's output is written to, as <name>-<run>.log, and each warm-up run's as <name>-warm-up-<run>.log

    .PARAMETER UndisturbedRuns
    How many undisturbed runs each command line needs

    .PARAMETER MaxOtherCoresBusy
    The most cores the rest of the machine may keep busy, on average, during a run that counts, and before a run starts.
    Magnus's machine keeps about 3 of its 32 busy when nothing else runs (7-9% at night, 2026-11-27 and 28), so less than
    that is never reached there.

    .PARAMETER WarmUpRuns
    How many times each command line runs first, uncounted: so that the runs that count find the file cache warm, and what
    the first run builds or restores already done

    .PARAMETER TimeLimitMinutes
    Stops after this long, with what it has, when the machine is too busy for the runs it needs

    .PARAMETER IncludeFailedRuns
    Counts a run that exits with a non-zero exit code like any other, as for a test run in which a flaky test failed, whose
    time is still that of the whole run. Without it, the first such run stops the comparison.

    .OUTPUTS
    PSCustomObject for each command line, with properties:
    - Name: its name
    - UndisturbedRuns: how many undisturbed runs it had
    - MedianSeconds, MinimumSeconds: the wall time of its undisturbed runs
    - MedianProcessorSeconds: the processor time of its undisturbed runs' work, CommandProcessorSeconds
    - MedianPeakJobMemoryMegabytes: the peak memory of its undisturbed runs' work, PeakJobMemoryMegabytes
    - DisturbedRuns: how many of its runs were disturbed and didn't count
    - Runs: each of its runs, in the order they ran, the disturbed ones included: what C-Measure-Command measured, with
      Undisturbed, whether the run counted, and Log, the file its output went to

    .EXAMPLE
    C-Compare-Commands -CommandLines @{ main = 'cd /d C:\Dev\Compze && dotnet build Compze.AllProjects.slnx'; branch = 'cd /d C:\Dev\Compze.worktrees\my-branch && dotnet build Compze.AllProjects.slnx' } -OutputDirectory C:\Dev\comparison
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory)]
        [hashtable]$CommandLines,

        [Parameter(Mandatory)]
        [string]$OutputDirectory,

        [int]$UndisturbedRuns = 5,

        [double]$MaxOtherCoresBusy = 4,

        [int]$WarmUpRuns = 1,

        [int]$TimeLimitMinutes = 60,

        [switch]$IncludeFailedRuns
    )

    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    $deadline = (Get-Date).AddMinutes($TimeLimitMinutes)
    $names = @($CommandLines.Keys | Sort-Object)
    $runs = @{}
    foreach ($name in $names) { $runs[$name] = [System.Collections.Generic.List[object]]::new() }

    function Get-UndisturbedRuns([string]$name) { @($runs[$name] | Where-Object { $_.Undisturbed }) }

    function Measure-Run([string]$name, [string]$run) {
        $log = Join-Path $OutputDirectory "$name-$run.log"
        $measurement = C-Measure-Command -CommandLine $CommandLines[$name] -OutputPath $log
        $measurement | Add-Member -NotePropertyName Undisturbed -NotePropertyValue ($measurement.OtherAverageCoresBusy -le $MaxOtherCoresBusy)
        $measurement | Add-Member -NotePropertyName Log -NotePropertyValue $log
        if ($measurement.ExitCode -ne 0) {
            if (-not $IncludeFailedRuns) { throw "$name exited with $($measurement.ExitCode): see $log" }
            Write-Host "$name run $run exited with $($measurement.ExitCode): see $log" -ForegroundColor DarkGray
        }
        $measurement
    }

    foreach ($name in $names) {
        for ($warmUpRun = 1; $warmUpRun -le $WarmUpRuns; $warmUpRun++) {
            if (Wait-UntilTheMachineIsQuiet -MaxBusyCores $MaxOtherCoresBusy -Deadline $deadline) { $null = Measure-Run $name "warm-up-$warmUpRun" }
        }
    }

    while ((Get-Date) -lt $deadline -and @($names | Where-Object { (Get-UndisturbedRuns $_).Count -lt $UndisturbedRuns }).Count -gt 0) {
        foreach ($name in $names | Where-Object { (Get-UndisturbedRuns $_).Count -lt $UndisturbedRuns }) {
            if (-not (Wait-UntilTheMachineIsQuiet -MaxBusyCores $MaxOtherCoresBusy -Deadline $deadline)) { break }
            $run = $runs[$name].Count + 1
            $measurement = Measure-Run $name $run
            $runs[$name].Add($measurement)
            if (-not $measurement.Undisturbed) {
                Write-Host "$name run $run was disturbed: the rest of the machine kept $($measurement.OtherAverageCoresBusy) cores busy" -ForegroundColor DarkGray
            }
        }
    }

    foreach ($name in $names) {
        $undisturbed = Get-UndisturbedRuns $name
        $seconds = @($undisturbed.ElapsedSeconds | Sort-Object)
        $processorSeconds = @($undisturbed.CommandProcessorSeconds | Sort-Object)
        $peakJobMemory = @($undisturbed.PeakJobMemoryMegabytes | Sort-Object)
        [pscustomobject]@{
            Name                   = $name
            UndisturbedRuns        = $undisturbed.Count
            MedianSeconds          = if ($seconds.Count) { $seconds[[math]::Floor($seconds.Count / 2)] } else { $null }
            MinimumSeconds         = if ($seconds.Count) { $seconds[0] } else { $null }
            MedianProcessorSeconds = if ($processorSeconds.Count) { $processorSeconds[[math]::Floor($processorSeconds.Count / 2)] } else { $null }
            MedianPeakJobMemoryMegabytes = if ($peakJobMemory.Count) { $peakJobMemory[[math]::Floor($peakJobMemory.Count / 2)] } else { $null }
            DisturbedRuns          = $runs[$name].Count - $undisturbed.Count
            Runs                   = $runs[$name].ToArray()
        }
    }
}

function Wait-UntilTheMachineIsQuiet {
    # Waits until the machine has kept no more than MaxBusyCores cores busy over the last few seconds: true when it is, false
    # at the deadline
    param([double]$MaxBusyCores, [datetime]$Deadline)

    while ((Get-Date) -lt $Deadline) {
        $busyPercent = (1..3 | ForEach-Object {
                (Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'").PercentProcessorTime
                Start-Sleep -Seconds 1
            } | Measure-Object -Average).Average
        if ($busyPercent / 100 * [Environment]::ProcessorCount -le $MaxBusyCores) { return $true }
        Start-Sleep -Seconds 10
    }
    return $false
}
