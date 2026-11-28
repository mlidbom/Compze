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
