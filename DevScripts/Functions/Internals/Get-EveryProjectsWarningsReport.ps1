function Get-EveryProjectsWarningsReport {
    <#
    .SYNOPSIS
    What C-Build says after a build of how many projects it compiled, and of the warnings in every project, compiled or not

    .DESCRIPTION
    MSBuild reports a project's warnings only in a build that compiles it: after an up-to-date build it says "0 Warning(s)"
    whatever the code holds. So the report adds, for each project the build didn't compile, the warnings its last compile
    reported, from the error log the compiler wrote beside its assembly (Get-LastCompileOfEachProject), and counts them with
    those the build reported. A project whose last compile's warnings are unknown is named, with why, and the count says
    which projects it covers.

    .PARAMETER SolutionPath
    The solution that was built.

    .PARAMETER BuildStartedAtUtc
    When the build started: a project whose assembly was written since, the build compiled.

    .PARAMETER WarningsTheBuildReportedLog
    The log of MSBuild's file logger, with WarningsOnly, of the build.

    .OUTPUTS
    The report's lines.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$SolutionPath,
        [Parameter(Mandatory)][datetime]$BuildStartedAtUtc,
        [Parameter(Mandatory)][string]$WarningsTheBuildReportedLog
    )

    function Format-Count([int]$Count, [string]$Noun) { if ($Count -eq 1) { "1 $Noun" } else { "$Count $($Noun)s" } }
    function Test-CompiledByTheBuild($LastCompile) { $null -ne $LastCompile.CompiledAtUtc -and $LastCompile.CompiledAtUtc -ge $BuildStartedAtUtc }
    # Once each: MSBuild may report a warning more than once, such as a NuGet warning in the restore and again in the build
    function Read-WarningsTheBuildReported { Get-Content -LiteralPath $WarningsTheBuildReportedLog | Where-Object { $_ -match ': warning ' } | Select-Object -Unique }

    $warningsTheBuildReported = @(Read-WarningsTheBuildReported)
    $lastCompiles = @(Get-LastCompileOfEachProject -SolutionPath $SolutionPath)
    $compiledByTheBuild = @($lastCompiles | Where-Object { Test-CompiledByTheBuild $_ })
    $compiledEarlier = @($lastCompiles | Where-Object { -not (Test-CompiledByTheBuild $_) })
    $compiledEarlierWithKnownWarnings = @($compiledEarlier | Where-Object { $null -ne $_.Warnings })
    $compiledEarlierWithUnknownWarnings = @($compiledEarlier | Where-Object { $null -eq $_.Warnings })
    $warningsOfEarlierCompiles = @($compiledEarlierWithKnownWarnings | ForEach-Object { $_.Warnings })

    "C-Build compiled $($compiledByTheBuild.Count) of $(Format-Count $lastCompiles.Count 'project')."
    if ($compiledEarlierWithKnownWarnings.Count -gt 0) {
        if ($warningsOfEarlierCompiles.Count -eq 0) {
            "The last compiles of the $($compiledEarlierWithKnownWarnings.Count) others reported no warnings."
        } else {
            "The last compiles of the $($compiledEarlierWithKnownWarnings.Count) others reported $(Format-Count $warningsOfEarlierCompiles.Count 'warning'):"
            $warningsOfEarlierCompiles
        }
    }
    if ($compiledEarlierWithUnknownWarnings.Count -gt 0) {
        $whyEachIsUnknown = ($compiledEarlierWithUnknownWarnings | ForEach-Object { "$($_.Project) ($($_.WhyTheWarningsAreUnknown))" }) -join ', '
        "The warnings of $($compiledEarlierWithUnknownWarnings.Count) others are unknown: $whyEachIsUnknown. C-Build -Clean compiles every project."
    }

    $warningsInEveryProject = $warningsTheBuildReported.Count + $warningsOfEarlierCompiles.Count
    $whichProjects = if ($compiledEarlierWithUnknownWarnings.Count -eq 0) { "all $($lastCompiles.Count) projects" } else { "the $($lastCompiles.Count - $compiledEarlierWithUnknownWarnings.Count) projects whose warnings are known" }
    "Warnings in $whichProjects`: $warningsInEveryProject, of which this build reported $($warningsTheBuildReported.Count)."
}
