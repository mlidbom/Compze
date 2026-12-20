# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Update-TestAssembliesThatPassedRecord {
    <#
    .SYNOPSIS
    Records each test assembly that passed with the hashes of its inputs as they are now, and forgets each that failed

    .DESCRIPTION
    C-Test skips a test assembly whose inputs hash the same as when it passed (Compare-TestAssembliesWithTheirLastPass). A
    failure with the same inputs disproves the pass, so a test assembly that failed is forgotten until it passes again.
    The record is $script:TestAssembliesThatPassedRecordPath, stored by Internals/PassedTestAssemblyRecord.cs.

    .PARAMETER Passed
    The DLLs of the test assemblies that passed

    .PARAMETER Failed
    The DLLs of the test assemblies that failed

    .PARAMETER TestProcessEnvironmentVariables
    The environment variables the run gave its test processes alone, by name, as C-Run-TestRun takes them: they are among
    the inputs recorded
    #>
    [CmdletBinding()]
    param(
        [string[]]$Passed = @(),
        [string[]]$Failed = @(),
        [hashtable]$TestProcessEnvironmentVariables = @{}
    )

    $environmentVariables = @($TestProcessEnvironmentVariables.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" })
    # Standard error is captured too: it holds the reason a failure gives.
    $output = dotnet run --file (Join-Path $PSScriptRoot 'PassedTestAssemblyRecord.cs') -- update $script:TestAssembliesThatPassedRecordPath --test-process-environment-variables @environmentVariables --passed @Passed --failed @Failed 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Recording the test assemblies that passed failed:`n$(($output | ForEach-Object { "$_" }) -join "`n")"
    }
}
