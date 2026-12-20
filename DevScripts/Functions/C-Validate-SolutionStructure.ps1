# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Validate-SolutionStructure {
    <#
    .SYNOPSIS
    Validates the Compze solution structure: fails, listing the violations, unless it is sound

    .DESCRIPTION
    Checks that:
    1. Every solution file at the repository root (*.slnx) names only project files that exist. A solution that names a
       project that is gone fails to restore.
    2. Every project under src/ and test/ has the flat layout: src/<ProjectName>/<ProjectName>.csproj, or the same under
       test/, each project in a top-level folder of its own. The website, the solution-structure projects and the msbuild
       tasks are exempt.

    Silent when the structure is sound. C-Build runs it before building, and the build-and-test action of the CI workflow
    runs the same checks before its builds (.github/scripts/Assert-SolutionStructure.ps1). The checks themselves are in
    .github/scripts/lib/SolutionStructure.ps1. They read files only, and take a fraction of a second.

    .EXAMPLE
    C-Validate-SolutionStructure
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param()

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/SolutionStructure.ps1")

    $violations = @(Get-SolutionStructureViolations)
    if ($violations.Count -gt 0) {
        $violations | ForEach-Object { Write-Host $_ -ForegroundColor Red }
        Write-CommandFailure -Command $PSCmdlet -Message "The solution structure has $($violations.Count) violation(s), listed above."
        return
    }

    $global:LASTEXITCODE = 0
}
