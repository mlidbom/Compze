function Get-ArgumentsThatKeepABuildToItsShareOfTheMachine {
    <#
    .SYNOPSIS
    What the scripts' builds, packs and cleans pass to MSBuild to keep to their share of the machine

    .DESCRIPTION
    -maxCpuCount, how many MSBuild nodes the build uses, and -lowPriority, which runs MSBuild and its nodes below normal
    priority, so that the rest of the machine's work comes first.

    Not for dotnet test: its test hosts would inherit the low priority, and tests that wait on time would fail on a busy
    machine.

    Node reuse is left to MSBuild: it keeps its nodes after a build, for the next build to reuse, unless the environment
    variable MSBUILDDISABLENODEREUSE is 1.

    .PARAMETER MaxCpuCount
    How many MSBuild nodes the build uses: the -MaxCpuCount the command that builds was given, or its default.
    #>
    param([Parameter(Mandatory)][ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount)

    @("-maxCpuCount:$MaxCpuCount", '-lowPriority')
}
