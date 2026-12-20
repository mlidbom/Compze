function Get-SolutionWarningsReport {
    <#
    .SYNOPSIS
    What C-Build says after a build of how many projects it compiled, and of the warnings in every project, compiled or not

    .DESCRIPTION
    MSBuild reports a project's warnings only in a build that compiles it: after an up-to-date build it says "0 Warning(s)"
    whatever the code holds. So the report adds, for each project the build didn't compile, the warnings its last compile
    reported, from the error log the compiler wrote beside its assembly (Get-LatestProjectCompilations), and counts them with
    those the build reported. A project whose last compile's warnings are unknown is named, with why, and the count says
    which projects it covers.

    .PARAMETER SolutionPath
    The solution that was built.

    .PARAMETER BuildStartedAtUtc
    When the build started: a project whose assembly was written since, the build compiled.

    .PARAMETER BuildWarningsLog
    The log of MSBuild's file logger, with WarningsOnly, of the build.

    .OUTPUTS
    The report's lines.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$SolutionPath,
        [Parameter(Mandatory)][datetime]$BuildStartedAtUtc,
        [Parameter(Mandatory)][string]$BuildWarningsLog
    )

    function Format-Count([int]$Count, [string]$Noun) { if ($Count -eq 1) { "1 $Noun" } else { "$Count $($Noun)s" } }
    function Test-CurrentBuildCompilation($LastCompile) { $null -ne $LastCompile.CompiledAtUtc -and $LastCompile.CompiledAtUtc -ge $BuildStartedAtUtc }
    # Once each: MSBuild may report a warning more than once, such as a NuGet warning in the restore and again in the build
    function Read-BuildWarnings { Get-Content -LiteralPath $BuildWarningsLog | Where-Object { $_ -match ': warning ' } | Select-Object -Unique }

    $buildWarnings = @(Read-BuildWarnings)
    $lastCompiles = @(Get-LatestProjectCompilations -SolutionPath $SolutionPath)
    $recompiledProjects = @($lastCompiles | Where-Object { Test-CurrentBuildCompilation $_ })
    $compiledEarlier = @($lastCompiles | Where-Object { -not (Test-CurrentBuildCompilation $_) })
    $previousCompilationsWithWarningsData = @($compiledEarlier | Where-Object { $null -ne $_.Warnings })
    $previousCompilationsWithoutWarningsData = @($compiledEarlier | Where-Object { $null -eq $_.Warnings })
    $previousWarnings = @($previousCompilationsWithWarningsData | ForEach-Object { $_.Warnings })

    "C-Build compiled $($recompiledProjects.Count) of $(Format-Count $lastCompiles.Count 'project')."
    if ($previousCompilationsWithWarningsData.Count -gt 0) {
        if ($previousWarnings.Count -eq 0) {
            "The last compiles of the $($previousCompilationsWithWarningsData.Count) others reported no warnings."
        } else {
            "The last compiles of the $($previousCompilationsWithWarningsData.Count) others reported $(Format-Count $previousWarnings.Count 'warning'):"
            $previousWarnings
        }
    }
    if ($previousCompilationsWithoutWarningsData.Count -gt 0) {
        $missingWarningReasons = ($previousCompilationsWithoutWarningsData | ForEach-Object { "$($_.Project) ($($_.MissingWarningsReason))" }) -join ', '
        "The warnings of $($previousCompilationsWithoutWarningsData.Count) others are unknown: $missingWarningReasons. C-Build -Clean compiles every project."
    }

    $totalWarningCount = $buildWarnings.Count + $previousWarnings.Count
    $warningCountScope = if ($previousCompilationsWithoutWarningsData.Count -eq 0) { "all $($lastCompiles.Count) projects" } else { "the $($lastCompiles.Count - $previousCompilationsWithoutWarningsData.Count) projects whose warnings are known" }
    "Warnings in $warningCountScope`: $totalWarningCount, of which this build reported $($buildWarnings.Count)."
}
