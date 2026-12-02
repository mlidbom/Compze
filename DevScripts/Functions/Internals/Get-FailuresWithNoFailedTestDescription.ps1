function Get-FailuresWithNoFailedTestDescription {
    <#
    .SYNOPSIS
    Describes how test assembly runs failed without a failed test, for the end of C-Test's failure message

    .DESCRIPTION
    C-Test's count of failed tests says nothing of a test assembly run that failed without a failed test. Returns the text
    to append to the failure message:
    - how many test assembly runs aborted, and which assemblies had no test host, such as a project under test/ that holds
      no tests and doesn't set IsTestProject to false;
    - which test assemblies' runs failed with no test failing, and the errors their runs reported, such as a test process
      that died: the console's summary for such a run may read Passed!, with fewer tests than the assembly has.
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
        $withNoTestHost = @($TestRunResults | ForEach-Object { $_.AssembliesWithNoTestHost } | Sort-Object -Unique)
        if ($withNoTestHost.Count -gt 0) {
            $description += ", finding no test host for $($withNoTestHost -join ', ')"
        }
    }

    $failedWithNoFailedTest = @($TestRunResults | ForEach-Object { $_.TestAssemblyRuns } | Where-Object { -not $_.Passed -and $_.FailedTests -eq 0 })
    foreach ($run in $failedWithNoFailedTest) {
        $description += ", and the run of $([System.IO.Path]::GetFileName($run.Path)) failed with no test failing: $(($run.Errors | ForEach-Object { "$_".Trim() }) -join ' ')"
    }
    return $description
}
