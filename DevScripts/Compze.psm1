# Compze Development Module
# This module provides convenient commands for Compze development

$script:CompzeRoot = Split-Path -Parent $PSScriptRoot

# Common paths used across multiple functions
$script:CompzeSrcRoot = Join-Path $script:CompzeRoot "src"
$script:CompzeSolutionPath = Join-Path $script:CompzeRoot "Compze.AllProjects.slnx"
# Where Set-CombinationsFileCopies records the copies it changes, for Restore-CombinationsFileCopies. An obj folder, which git ignores.
$script:CombinationsFileCopiesRecordPath = Join-Path $script:CompzeRoot "obj\combinations-file-copies-to-restore.json"
# Where C-Test records the test assemblies that passed, with the hashes of their inputs, to skip each until its inputs change.
$script:TestAssembliesThatPassedRecordPath = Join-Path $script:CompzeRoot "obj\test-assemblies-that-passed.json"

# How many MSBuild nodes the scripts' builds, packs and cleans use, passed as -maxCpuCount: 8, or one for each logical
# processor on a machine with fewer. dotnet's own default, one for each logical processor, builds no faster on a machine
# with more, and takes more of its processor time: dev_docs/msbuild-node-counts-of-builds-and-test-runs.md.
$script:BuildNodeCount = [Math]::Min(8, [Environment]::ProcessorCount)
# What the scripts' builds, packs and cleans pass to MSBuild to keep to their share of the machine: the node count above,
# and -lowPriority, which runs MSBuild and its nodes below normal priority, so that the rest of the machine's work comes
# first. Not for dotnet test: its test hosts would inherit the low priority, and tests that wait on time would fail on a
# busy machine.
$script:ArgumentsThatKeepABuildToItsShareOfTheMachine = @("-maxCpuCount:$script:BuildNodeCount", '-lowPriority')
# How many test assemblies C-Test and C-Run-TestRun run at once unless told otherwise, passed to dotnet test as -maxCpuCount:
# 8, or one for each logical processor on a machine with fewer. A run takes no longer than with 16 or 32 at once, since the
# slowest test assembly takes most of it, for less processor time: measured in the same document.
$script:DefaultMaxParallelTestAssemblies = [Math]::Min(8, [Environment]::ProcessorCount)
# How many test collections C-Test and C-Run-TestRun have xUnit run at once within each test assembly unless told otherwise
# (xUnit's MaxParallelThreads): 8, or one for each logical processor, xUnit's own default, on a machine with fewer. With 8
# test assemblies at once, it cut a run's processor time by 18% at the same wall time: measured in the same document. And
# MySQL's DDL throughput stops rising at about 8 statements at once: https://github.com/mlidbom/Compze.DbPool/blob/main/src/Compze.DbPool.MySql/dev_docs/why-resets-take-seconds-on-mysql.md.
$script:DefaultMaxParallelTestThreads = [Math]::Min(8, [Environment]::ProcessorCount)

# Import all function files from the Functions directory and collect function names
$functionFiles = @()
$functionFiles += Get-ChildItem -Path (Join-Path $PSScriptRoot "Functions") -Filter "*.ps1" -ErrorAction SilentlyContinue
$functionFiles += Get-ChildItem -Path (Join-Path $PSScriptRoot "Functions\Internals") -Filter "*.ps1" -ErrorAction SilentlyContinue

$functionNames = @()

foreach ($file in $functionFiles) {
    . $file.FullName
    
    # Extract function name from file name (assumes file name matches function name)
    $functionName = $file.BaseName
    $functionNames += $functionName
}

# Export all functions. The C- prefix indicates "public" API functions.
Export-ModuleMember -Function $functionNames
