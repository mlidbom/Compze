function Get-DbPoolServiceOfTheTestProjects {
    <#
    .SYNOPSIS
    The DbPool service address selected by a Compze checkout's build targets and the current build environment

    .DESCRIPTION
    Compze's tests use the DbPool service on their own machine unless CompzeDbPoolService is set before building.
    Older checkouts selected a remote service in Directory.Build.targets. Evaluating the workload checkout's targets
    also picks up that setting when comparing builds from before and after the change.

    .PARAMETER Checkout
    The root of the Compze checkout
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$Checkout
    )

    $named = dotnet msbuild (Join-Path $Checkout 'Directory.Build.targets') -getProperty:CompzeDbPoolService -p:IsTestProject=true
    if ($LASTEXITCODE -ne 0) { throw "Evaluating $Checkout's Directory.Build.targets failed (exit $LASTEXITCODE): $named" }
    if ($named) { "$named".Trim() } else { '127.0.0.1:7531' }
}
