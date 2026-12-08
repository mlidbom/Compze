function Get-DbPoolServiceOfTheTestProjects {
    <#
    .SYNOPSIS
    The address of the DbPool service the test projects of a Compze checkout borrow from, such as threadripper:7531

    .DESCRIPTION
    A test process borrows its databases from the DbPool service its project's build property CompzeDbPoolService names,
    which Compze's Directory.Build.targets sets for every test project, or from the one on this machine at port 7531 without
    it. This evaluates the checkout's Directory.Build.targets as a test project's build would, an environment variable
    CompzeDbPoolService included, and gives 127.0.0.1:7531 when it names none, as in a checkout that predates the setting.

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
