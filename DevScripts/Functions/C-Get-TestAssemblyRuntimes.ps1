function C-Get-TestAssemblyRuntimes {
    <#
    .SYNOPSIS
    Reports how long each test assembly took in a test run, from the run's TRX files

    .DESCRIPTION
    Reads the TRX files a run of C-Test stores with -ResultsDirectory, one for each test assembly, and gives for each assembly
    how many tests it ran, how long it ran, and how long its tests took added together.

    Assemblies run side by side, and each runs its test classes side by side, so the wall times overlap: their sum is more
    than the run took, and an assembly's summed test time can be more than its wall time.

    .PARAMETER ResultsFolder
    A folder of TRX files, or the folder given to C-Test's -ResultsDirectory, which stores each run in a folder of its own: of
    those, the newest is read.

    .OUTPUTS
    PSCustomObject per test assembly, slowest first, with properties:
    - Assembly: the test assembly's file name, without its extension
    - Tests: how many test results it has
    - TestsOnCombinations: how many of those ran on a combination of pluggable components, which run once per combination
    - WallSeconds: from the assembly's start to its finish, as its TRX file records them
    - SummedTestSeconds: its tests' durations added together

    .EXAMPLE
    C-Test -ResultsDirectory $env:TEMP\test-results
    C-Get-TestAssemblyRuntimes $env:TEMP\test-results | Format-Table
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory, Position = 0)]
        [string]$ResultsFolder
    )

    $resultsFiles = @(Get-ChildItem -LiteralPath $ResultsFolder -Filter *.trx -File)
    if ($resultsFiles.Count -eq 0) {
        $newestRun = Get-ChildItem -LiteralPath $ResultsFolder -Directory |
            Where-Object { Get-ChildItem -LiteralPath $_.FullName -Filter *.trx -File | Select-Object -First 1 } |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
        if (-not $newestRun) { throw "No TRX files in $ResultsFolder, nor in a folder in it." }
        $resultsFiles = @(Get-ChildItem -LiteralPath $newestRun.FullName -Filter *.trx -File)
    }

    # SqlLayer:DIContainer:Transport, as a test's name shows the combination it ran on.
    $combinationPattern = '(MsSql|PgSql|MySql):[A-Za-z]+:[A-Za-z]+'

    $resultsFiles | ForEach-Object {
        [xml]$run = Get-Content -LiteralPath $_.FullName -Raw
        $results = @($run.TestRun.Results.UnitTestResult)
        $firstTest = @($run.TestRun.TestDefinitions.UnitTest)[0]
        [PSCustomObject]@{
            Assembly = [System.IO.Path]::GetFileNameWithoutExtension($firstTest.storage)
            Tests = $results.Count
            TestsOnCombinations = @($results | Where-Object { $_.testName -match $combinationPattern }).Count
            WallSeconds = [math]::Round(([datetimeoffset]$run.TestRun.Times.finish - [datetimeoffset]$run.TestRun.Times.start).TotalSeconds, 1)
            SummedTestSeconds = [math]::Round(($results | ForEach-Object { ([timespan]$_.duration).TotalSeconds } | Measure-Object -Sum).Sum, 1)
        }
    } | Sort-Object WallSeconds -Descending
}
