# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Build {
    <#
    .SYNOPSIS
    Builds the Compze solution
    
    .DESCRIPTION
    Builds the Compze solution. Optionally performs a deep clean before building.

    Builds with 8 MSBuild nodes (-maxCpuCount:8), or one for each logical processor on a machine with fewer, where dotnet
    by default starts one for each logical processor: on a machine with more, 8 build no slower, and take less of its
    processor time. dev_docs/msbuild-node-counts-of-builds-and-test-runs.md has the measurements. MSBuild and its nodes run
    below normal priority (-lowPriority), so that the rest of the machine's work comes first.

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
    
    .PARAMETER WhatIf
    Shows what would be deleted by git clean without actually deleting anything (only applies with -FullGitReset).
    
    .EXAMPLE
    C-Build
    Builds the solution
    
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
        [switch]$FullGitReset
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

    # Fail loudly if the .claude/ symlinks into .claude-shared/ have degraded into plain files
    C-Verify-ClaudeConfigSymlinks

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
                C-Clean -FullGitReset
            }
        }
        elseif ($Clean) {
            C-Clean
        }
        
        dotnet build $script:CompzeSolutionPath $script:ArgumentsThatKeepABuildToItsShareOfTheMachine

        if ($LASTEXITCODE -ne 0) {
            Write-CommandFailure -Command $PSCmdlet -Message "Build failed!"
            return
        }
        
        # Set success exit code
        $global:LASTEXITCODE = 0
    } finally {
        Pop-Location
    }
}
