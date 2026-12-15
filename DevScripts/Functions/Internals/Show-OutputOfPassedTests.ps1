function Show-OutputOfPassedTests {
    <#
    .SYNOPSIS
    Shows what each test that passed wrote to its test output, such as a performance test's measurements

    .DESCRIPTION
    dotnet test's console shows a test's output, what it wrote to xUnit's ITestOutputHelper, only when the test failed.
    This shows it for the tests that passed, under a heading, each test's name followed by its output, indented, in the
    order of their names. Shows nothing when no test that passed wrote any.

    .PARAMETER OutputOfPassedTests
    The OutputOfPassedTests of a result of C-Run-TestRun
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyCollection()]
        [object[]]$OutputOfPassedTests
    )

    if ($OutputOfPassedTests.Count -eq 0) { return }

    Write-Host "`n=== The output of the tests that passed ===" -ForegroundColor Cyan
    foreach ($test in $OutputOfPassedTests | Sort-Object TestName) {
        Write-Host $test.TestName -ForegroundColor DarkGray
        $test.Output | ForEach-Object { Write-Host "    $_" }
    }
}
