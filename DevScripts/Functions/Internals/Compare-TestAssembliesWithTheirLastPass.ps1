function Compare-TestAssembliesWithTheirLastPass {
    <#
    .SYNOPSIS
    Compares each test assembly that C-Test has recorded as passed with what it was when it passed: unchanged, C-Test skips it

    .DESCRIPTION
    A test assembly is unchanged when its inputs, what it loads when it runs, hash the same as when it passed: the files in its
    output folder, and the environment its tests read. A run of it would then run the same code on the same inputs.
    Internals/TestAssembliesThatPassed.cs, which dotnet run builds the first time, says what counts and how it is hashed.

    A test assembly whose project sets CompzeTestsReadOutsideTheOutputFolder to true is never unchanged: its output folder
    doesn't hold all it reads.

    .OUTPUTS
    PSCustomObject for each test assembly in the record that is still built, with properties:
    - Path: the test assembly's DLL
    - Name: its name, without the extension
    - Unchanged: whether its inputs are what they were when it passed
    - WhyItRuns: when it isn't unchanged, why, such as which of its inputs changed
    #>
    [CmdletBinding()]
    param()

    $comparisons = dotnet run --file (Join-Path $PSScriptRoot 'TestAssembliesThatPassed.cs') -- unchanged $script:TestAssembliesThatPassedRecordPath
    if ($LASTEXITCODE -ne 0) {
        throw "Comparing the test assemblies with their last pass failed:`n$($comparisons -join "`n")"
    }
    return @($comparisons | ConvertFrom-Json)
}
