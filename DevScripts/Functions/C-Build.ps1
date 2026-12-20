# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Build {
    <#
    .SYNOPSIS
    Builds the whole Compze solution

    .DESCRIPTION
    Builds the whole Compze solution, Compze.AllProjects.slnx: every project, in Debug. Optionally performs a deep clean
    before building.

    After the build it says how many projects it compiled, and counts the warnings in every project, compiled or not, in its
    last line: "Warnings in all 110 projects: 0, of which this build reported 0." MSBuild reports a project's warnings only
    in a build that compiles it, so its own "0 Warning(s)" after an up-to-date build says nothing of the code. For each
    project it didn't compile, C-Build lists the warnings its last compile reported, which the compiler wrote to an error
    log beside the assembly it compiled (ErrorLog in Directory.Build.targets; any build writes it, Rider's too). A project
    whose last compile left no error log, such as one by a build of a commit from before ErrorLog was set, is named, and
    the count says it leaves that project out: C-Build -Clean compiles every project again.

    Builds with 8 MSBuild nodes (-maxCpuCount:8), or one for each logical processor on a machine with fewer, unless given
    -MaxCpuCount, where dotnet by default starts one for each logical processor: on a machine with more, 8 build no slower,
    and take less of its processor time. dev_docs/msbuild-node-counts-of-builds-and-test-runs.md has the measurements.
    MSBuild and its nodes run below normal priority (-lowPriority), so that the rest of the machine's work comes first.

    A missing .claude-shared earns a warning. A symlink under .claude checked out as a plain file still fails the build.

    Before building it fails on a broken solution structure (C-Validate-SolutionStructure), such as a solution file that
    names a project file that doesn't exist.

    Before building it brings the project files' generated exclusions up to date
    (C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders), so that a new _docs folder's example code
    is compiled only by the Website project, never into the project it documents.
    
    .PARAMETER NoBuild
    Skip building entirely. Useful when called from scripts that may or may not need to build.
    When specified, returns immediately with success (exit code 0).
    
    .PARAMETER Clean
    Performs a deep clean before building. This runs 'dotnet clean' and then deletes all \obj\ folders.
    
    .PARAMETER FullGitReset
    Performs a full git reset that removes all untracked files and directories before building.
    This will backup TestUsingPluggableComponentCombinations before running git clean.
    Requires a clean working tree (no uncommitted changes). Implies -Clean.
    
    .PARAMETER MaxCpuCount
    How many MSBuild nodes the build uses, and the clean before it, passed to MSBuild as -maxCpuCount: by default 8, or one
    for each logical processor on a machine with fewer. Fewer leave more of the machine to its other work, such as when
    the machine's scheduler allows a build only so many.

    MSBuild retains its nodes after the build, for the next build to reuse, unless the environment variable
    MSBUILDDISABLENODEREUSE is 1: set it, as $env:MSBUILDDISABLENODEREUSE = '1', for a build that leaves no nodes behind,
    such as an aigent's on a machine that others' work shares.

    .PARAMETER WhatIf
    Shows what would be deleted by git clean without actually deleting anything (only applies with -FullGitReset).

    .EXAMPLE
    C-Build
    Builds the solution

    .EXAMPLE
    $env:MSBUILDDISABLENODEREUSE = '1'; C-Build -MaxCpuCount 4
    Builds the solution with 4 MSBuild nodes, which end with the build
    
    .EXAMPLE
    C-Build -NoBuild
    Returns immediately without building (useful for scripting)
    
    .EXAMPLE
    C-Build -Clean
    Performs a deep clean (dotnet clean + delete all \obj\ folders) then builds the solution
    
    .EXAMPLE
    C-Build -FullGitReset
    Performs a full git clean, then builds the solution
    
    .EXAMPLE
    C-Build -FullGitReset -WhatIf
    Shows what would be deleted by git clean without actually deleting anything
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param(
        [switch]$NoBuild,
        [switch]$Clean,
        [switch]$FullGitReset,
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )
    
    # If NoBuild is specified, return immediately with success
    if ($NoBuild) {
        $global:LASTEXITCODE = 0
        return
    }
    
    # Ensure pluggable component configuration files exist before building
    C-Set-PluggableComponents -EnsureValid

    # A killed C-Test -Combinations run leaves the test projects' copies of the configuration changed, with a record of what they were
    Restore-CombinationsFileCopies -WarnIfAnyAreRestored

    C-Verify-ClaudeConfigSymlinks -AllowMissingCatalog

    # A solution that names a project that is gone fails to restore, and nothing else would notice
    C-Validate-SolutionStructure
    if ($LASTEXITCODE -ne 0) {
        Write-CommandFailure -Command $PSCmdlet -Message "Not building: the solution structure is broken."
        return
    }

    # A new _docs folder, or a new nested project, gets its exclusion before it can be compiled into the wrong assembly
    C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders
    
    Push-Location $script:CompzeSrcRoot
    try {
        if ($FullGitReset) {
            if ($WhatIfPreference) {
                C-Clean -FullGitReset -WhatIf
                return
            } else {
                C-Clean -FullGitReset -MaxCpuCount $MaxCpuCount
            }
        }
        elseif ($Clean) {
            C-Clean -MaxCpuCount $MaxCpuCount
        }
        
        # The file logger writes each warning the build reports, for the report of every project's warnings. Quiet, or MSBuild
        # would pass it every detail from each node, which made an up-to-date build a second slower.
        $warningsTheBuildReportedLog = Join-Path $script:CompzeRoot 'obj\warnings-the-last-c-build-reported.log'
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $warningsTheBuildReportedLog) | Out-Null
        $buildStartedAtUtc = [DateTime]::UtcNow
        dotnet build $script:CompzeSolutionPath (Get-ArgumentsThatKeepABuildToItsShareOfTheMachine -MaxCpuCount $MaxCpuCount) -fileLogger "-fileLoggerParameters:LogFile=$warningsTheBuildReportedLog;WarningsOnly;Verbosity=quiet"

        if ($LASTEXITCODE -ne 0) {
            Write-CommandFailure -Command $PSCmdlet -Message "Build failed!"
            return
        }

        Get-EveryProjectsWarningsReport -SolutionPath $script:CompzeSolutionPath -BuildStartedAtUtc $buildStartedAtUtc -WarningsTheBuildReportedLog $warningsTheBuildReportedLog

        # Set success exit code
        $global:LASTEXITCODE = 0
    } finally {
        Pop-Location
    }
}
