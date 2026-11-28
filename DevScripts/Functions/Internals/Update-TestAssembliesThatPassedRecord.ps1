# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Update-TestAssembliesThatPassedRecord {
    <#
    .SYNOPSIS
    Records each test assembly that passed with the hashes of its inputs as they are now, and forgets each that failed

    .DESCRIPTION
    C-Test skips a test assembly whose inputs hash the same as when it passed (Compare-TestAssembliesWithTheirLastPass). A
    failure with the same inputs disproves the pass, so a test assembly that failed is forgotten until it passes again.
    The record is $script:TestAssembliesThatPassedRecordPath, kept by Internals/TestAssembliesThatPassed.cs.

    .PARAMETER Passed
    The DLLs of the test assemblies that passed

    .PARAMETER Failed
    The DLLs of the test assemblies that failed
    #>
    [CmdletBinding()]
    param(
        [string[]]$Passed = @(),
        [string[]]$Failed = @()
    )

    $output = dotnet run --file (Join-Path $PSScriptRoot 'TestAssembliesThatPassed.cs') -- update $script:TestAssembliesThatPassedRecordPath --passed @Passed --failed @Failed
    if ($LASTEXITCODE -ne 0) {
        throw "Recording the test assemblies that passed failed:`n$($output -join "`n")"
    }
}
