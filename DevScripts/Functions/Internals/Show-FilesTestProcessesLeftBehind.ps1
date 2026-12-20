function Show-FilesTestProcessesLeftBehind {
    <#
    .SYNOPSIS
    Shows, for each test assembly whose test process exited leaving files of Compze's testing code behind, what it left

    .DESCRIPTION
    Compze's testing code stores a test process's files in a directory of the process's own, which the process deletes as it
    exits. A file still open then can't be deleted, such as one of a TestingEndpointHost that a test never disposed. The
    process then writes to standard error "Compze couldn't delete all of the test process's directory", why, and each file
    left behind. xUnit's adapter puts standard error in the TRX file's standard output, which the run's TRX files are
    deleted with, so without this a test that leaks shows nowhere. This shows those lines under a heading that names the
    test assembly.

    Shows nothing for a test process that crashed: Show-OutputOfCrashedTestProcesses shows all it wrote. Shows nothing when
    no test process left anything behind.

    .PARAMETER TestAssemblyRuns
    The TestAssemblyRuns of a result of C-Run-TestRun
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyCollection()]
        [object[]]$TestAssemblyRuns
    )

    $failedToDelete = "Compze couldn't delete all of the test process's directory (.+?) as the process exited:"

    foreach ($run in $TestAssemblyRuns | Where-Object { -not $_.TestProcessCrashed }) {
        $report = @()
        $directory = $null
        foreach ($line in $run.Output) {
            if ($line -match $failedToDelete) {
                $directory = $Matches[1]
                $report += $line
            } elseif ($directory -and ($line.Contains('A file still open') -or $line.Contains($directory))) {
                $report += $line
            } else {
                $directory = $null
            }
        }
        if ($report) {
            Write-Host "`n=== The test process of $([System.IO.Path]::GetFileName($run.Path)) left files behind: a test left something open, such as a TestingEndpointHost it never disposed ===" -ForegroundColor Yellow
            $report | ForEach-Object { Write-Host $_ }
        }
    }
}
