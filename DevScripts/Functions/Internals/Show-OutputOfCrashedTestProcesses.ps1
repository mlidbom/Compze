function Show-OutputOfCrashedTestProcesses {
    <#
    .SYNOPSIS
    Shows, for each test assembly whose test process crashed, what its test process wrote to standard error: why it crashed

    .DESCRIPTION
    A test process that crashes, such as by Environment.FailFast, shows in dotnet test's console output only as
    [FATAL ERROR] Xunit.Sdk.TestPipelineException. What it wrote to standard error before it ended, such as FailFast's
    message and stack, and the lines Compze's default log backend writes, is in its TRX file's standard output: xUnit's
    adapter puts it there, among its own lines. What a test process writes to standard output is never captured. This shows
    the TRX file's standard output under a heading that names the test assembly. It leaves out the lines in which xUnit's
    adapter says how the run progresses, such as "Discovering:" and "Starting:". Output too long to read in the console is
    shown with its middle cut, saying how many lines were cut. The last line says where the TRX file is, with all of it.

    Shows nothing when no test process crashed.

    .PARAMETER TestAssemblyRuns
    The TestAssemblyRuns of a result of C-Run-TestRun
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyCollection()]
        [object[]]$TestAssemblyRuns
    )

    $mostLinesShownUncut = 60
    $linesShownFromTheStart = 40
    $linesShownFromTheEnd = 10

    foreach ($run in $TestAssemblyRuns | Where-Object TestProcessCrashed) {
        Write-Host "`n=== The test process of $([System.IO.Path]::GetFileName($run.Path)) crashed. What it wrote to standard error: ===" -ForegroundColor Red
        $lines = @($run.Output | Where-Object { $_ -notmatch '^\[xUnit\.net [\d:.]+\]\s+(xUnit\.net VSTest Adapter|Discovering:|Discovered:|Starting:|Finished:)\s' })
        if ($lines.Count -le $mostLinesShownUncut) {
            $lines | ForEach-Object { Write-Host $_ }
        } else {
            $lines | Select-Object -First $linesShownFromTheStart | ForEach-Object { Write-Host $_ }
            Write-Host "... $($lines.Count - $linesShownFromTheStart - $linesShownFromTheEnd) lines cut here, of $($lines.Count) ..." -ForegroundColor Yellow
            $lines | Select-Object -Last $linesShownFromTheEnd | ForEach-Object { Write-Host $_ }
        }
        Write-Host "Its TRX file, with all of it: $($run.ResultsFile)" -ForegroundColor DarkGray
    }
}
