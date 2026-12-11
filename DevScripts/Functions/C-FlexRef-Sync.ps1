# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-FlexRef-Sync {
    <#
    .SYNOPSIS
    Syncs FlexRef infrastructure for all solutions

    .DESCRIPTION
    Thin wrapper around 'dotnet flexref sync'. Updates Directory.Build.props,
    all .csproj flex references, and NCrunch .v3.ncrunchsolution files.

    Fails when the sync does, after what the tool wrote about why: such as when FlexRef.config.xml is missing, or a flex
    reference names a project that is gone and has no package reference to take its place. So do the project commands
    that end with it.

    .EXAMPLE
    C-FlexRef-Sync
    Syncs all FlexRef-managed files
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param()

    # The tool is built for an older runtime, and on it MSBuildLocator finds no SDK as new as the one global.json pins
    # ("No instances of MSBuild could be detected"). Rolling it forward to the newest runtime lets it load that SDK.
    $previousRollForward = $env:DOTNET_ROLL_FORWARD
    $env:DOTNET_ROLL_FORWARD = 'LatestMajor'
    try { dotnet flexref sync $script:CompzeRoot }
    finally { $env:DOTNET_ROLL_FORWARD = $previousRollForward }
    if ($LASTEXITCODE -ne 0) { throw "dotnet flexref sync failed with exit code $LASTEXITCODE, as it wrote above." }
}
