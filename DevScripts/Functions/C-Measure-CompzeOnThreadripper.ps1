function C-Measure-CompzeOnThreadripper {
    <#
    .SYNOPSIS
    Compares the database server work of Compze's suite across prebuilt checkouts on threadripper.

    .DESCRIPTION
    Run this command in the Compze checkout supplying C-Measure-DatabaseServerConnections. Each workload uses its own
    checkout's C-Test. Each round measures the checkouts in the same order on each combination, so changes in load
    over time affect both sides of a comparison. The Markdown summary gives the means over successful rounds and how
    many contributed. A failed round is reported and the command fails after writing the available results.

    Use the running-on-threadripper skill to reserve an undisturbed run, push each workload commit and the measuring
    commit, and make their worktrees side by side. In each new worktree attach Compze's shared catalog before C-Build.
    For an unreleased dependency, pin its trial version in the workload commit and use scp to send its nupkgs to
    that worktree's nupkgs folder before building. Other machines using the same database servers affect their counts.

    .PARAMETER Checkouts
    Sibling Compze worktree folders, in measurement order. Append #<variant> to measure the same build with different
    setup, for example after#wait0 and after#wait100.

    .PARAMETER Combinations
    The pluggable component combinations to measure separately.

    .PARAMETER Rounds
    The number of interleaved rounds per combination.

    .PARAMETER BeforeEachMeasurement
    Runs with the workload checkout as the current directory and its module imported, before counting starts.
    $name, $variant, $combination and $round identify the workload. Use it to start a variant's DbPool service.

    .PARAMETER AfterAllMeasurements
    Runs once after the rounds, including on failure. Use it to stop a service started for a variant.

    .EXAMPLE
    git push threadripper:C:/Dev/AgentTMP/runs/Compze.git HEAD:refs/heads/after
    ssh threadripper 'git -C C:/Dev/AgentTMP/runs/Compze.git worktree add --detach C:/Dev/AgentTMP/runs/Compze/after after'
    ssh threadripper 'Set-Location C:/Dev/AgentTMP/runs/Compze/after -ErrorAction Stop; & "$env:ProgramFiles/Git/bin/sh.exe" .claude/attach-shared-claude-config.sessionstart-hook.sh; if ($LASTEXITCODE) { exit $LASTEXITCODE }; Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking -ErrorAction Stop; C-Build; exit $LASTEXITCODE'
    From the local after checkout, given the bare repository prepared by the skill. Prepare before in the same way.

    .EXAMPLE
    ssh threadripper 'Import-Module C:/Dev/AgentTMP/runs/Compze/after/DevScripts/Compze.psm1 -DisableNameChecking -ErrorAction Stop; C-Measure-CompzeOnThreadripper -Checkouts before,after -Rounds 2'
    Uses after's measuring command for both builds. The summary is printed and saved in after's obj directory.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string[]] $Checkouts,
        [string[]] $Combinations = @('PgSql:Microsoft:NamedPipes', 'MySql:Microsoft:NamedPipes'),
        [ValidateRange(1, 10)] [int] $Rounds = 1,
        [string] $BeforeEachMeasurement = '',
        [string] $AfterAllMeasurements = ''
    )

    $ErrorActionPreference = 'Stop'
    $folderOfTheCheckouts = Split-Path $script:CompzeRoot
    $summaryPath = Join-Path $script:CompzeRoot "obj/database-server-round-means-$([guid]::NewGuid()).md"
    $measuringModule = $MyInvocation.MyCommand.Module
    $measureServerConnections = $measuringModule.ExportedCommands['C-Measure-DatabaseServerConnections']
    $comparisons = foreach ($combination in $Combinations) {
        $series = foreach ($measured in $Checkouts) {
            [pscustomobject]@{ Checkout = $measured; Runs = [Collections.Generic.List[object]]::new() }
        }
        [pscustomobject]@{ Combination = $combination; Checkouts = @($series) }
    }

    $beforeEach = [scriptblock]::Create($BeforeEachMeasurement)
    $afterAll = [scriptblock]::Create($AfterAllMeasurements)
    $failedRounds = 0
    Push-Location $script:CompzeRoot
    try {
        foreach ($round in 1..$Rounds) {
            foreach ($comparison in $comparisons) {
                $combination = $comparison.Combination
                foreach ($series in $comparison.Checkouts) {
                    $name, $variant = $series.Checkout -split '#', 2
                    $variant = [string]$variant
                    $checkout = Join-Path $folderOfTheCheckouts $name
                    try {
                        Set-Location -LiteralPath $checkout
                        Import-Module (Join-Path $checkout 'DevScripts/Compze.psm1') -Scope Local -DisableNameChecking
                        . $beforeEach
                        Set-Location -LiteralPath $checkout
                        Write-Host "Measuring $($series.Checkout) on $combination, round $round"
                        $log = Join-Path $checkout "obj/database-server-connections-$([guid]::NewGuid()).csv"
                        $quotedCombination = [Management.Automation.Language.CodeGeneration]::EscapeSingleQuotedStringContent($combination)
                        & $measureServerConnections -CountServerWork -Command "C-Test -All -NoBuild -Combinations '$quotedCombination'" -WorkloadCheckout $checkout -LogPath $log
                        $measurement = Get-Content -Raw -LiteralPath ([IO.Path]::ChangeExtension($log, '.summary.json')) | ConvertFrom-Json
                        $series.Runs.Add($measurement)
                    }
                    catch {
                        $failedRounds++
                        Write-Warning "Failed to measure $($series.Checkout) on $combination in round ${round}: $_"
                    }
                }
            }
        }
    }
    finally {
        try { . $afterAll }
        finally { Pop-Location }
    }

    [IO.Directory]::CreateDirectory((Split-Path $summaryPath)) | Out-Null
    $means = & $measuringModule.ExportedCommands['Format-CompzeMeasurementRoundMeans'] $comparisons $Rounds
    $means | Set-Content -LiteralPath $summaryPath
    $means
    Write-Host "Mean over successful measurement rounds: $summaryPath"
    if ($failedRounds) { throw "$failedRounds workload measurement(s) failed. Summary: $summaryPath" }
}
