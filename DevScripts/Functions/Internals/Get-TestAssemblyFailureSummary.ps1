function Get-TestAssemblyFailureSummary {
    <#
    .SYNOPSIS
    Describes how test assembly runs failed without a failed test, for the end of C-Test's failure message

    .DESCRIPTION
    C-Test's count of failed tests says nothing of a test assembly run that failed without a failed test. Returns the text
    to append to the failure message:
    - how many test assembly runs aborted, and which assemblies had no test host, such as a project under test/ that holds
      no tests and doesn't set IsTestProject to false;
    - which test assemblies dotnet test didn't find, as of test projects that aren't built, which a run with -NoBuild may
      try;
    - which test assemblies' test processes crashed, whose output Show-OutputOfCrashedTestProcesses has shown: the
      console's summary for such a run may read Passed!, with fewer tests than the assembly has;
    - which other test assemblies' runs failed with no test failing, and the errors their runs reported.
    Returns an empty string when there is nothing to describe.

    .PARAMETER TestRunResults
    The results of C-Run-TestRun, one for each iteration
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyCollection()]
        [object[]]$TestRunResults
    )

    $description = ''

    $abortedRuns = ($TestRunResults | Measure-Object -Property AbortedRuns -Sum).Sum
    if ($abortedRuns) {
        $description += ", and $abortedRuns test assembly run(s) aborted"
        $assembliesWithoutTestHost = @($TestRunResults | ForEach-Object { $_.AssembliesWithNoTestHost } | Sort-Object -Unique)
        if ($assembliesWithoutTestHost.Count -gt 0) {
            $description += ", finding no test host for $($assembliesWithoutTestHost -join ', ')"
        }
    }

    $assembliesNotFound = @($TestRunResults | ForEach-Object { $_.AssembliesNotFound } | Sort-Object -Unique)
    if ($assembliesNotFound.Count -gt 0) {
        $description += ", and dotnet test didn't find $($assembliesNotFound -join ', '): their test projects aren't built"
    }

    $testAssemblyRuns = @($TestRunResults | ForEach-Object { $_.TestAssemblyRuns })
    foreach ($run in $testAssemblyRuns | Where-Object TestProcessCrashed) {
        $description += ", and the test process of $([System.IO.Path]::GetFileName($run.Path)) crashed: what its run wrote is above"
    }

    $assemblyFailuresWithoutFailedTests = @($testAssemblyRuns | Where-Object { -not $_.Passed -and $_.FailedTests -eq 0 -and -not $_.TestProcessCrashed })
    foreach ($run in $assemblyFailuresWithoutFailedTests) {
        $description += ", and the run of $([System.IO.Path]::GetFileName($run.Path)) failed with no test failing: $(($run.Errors | ForEach-Object { "$_".Trim() }) -join ' ')"
    }
    return $description
}
