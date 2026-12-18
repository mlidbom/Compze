# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Verify-ClaudeConfigSymlinks {
    <#
    .SYNOPSIS
    Verifies the symlinks that select shared Claude config from .claude-shared/ into .claude/

    .DESCRIPTION
    Runs .claude-shared/git-scripts/verify-claude-symlinks.ps1, which checks that every symlink git
    tracks under .claude/ is a real symlink in the working tree resolving to an existing target.
    Guards against the silent Windows failure mode where a checkout with core.symlinks=false
    materializes committed symlinks as plain text files containing the target path — which Claude Code
    would then load as garbage rules/skills. Throws with fix instructions on failure; silent on success.

    .claude-shared is a git worktree of the machine's one clone of the catalog. The hook that starts
    an hsession attaches it, so a fresh checkout may lack both the catalog and its verifier.

    .PARAMETER AllowMissingCatalog
    C-Build can build without the catalog. When it is absent, check that the committed symlinks are
    symlinks in the checkout and warn that their targets cannot be verified.
    #>
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param([switch]$AllowMissingCatalog)

    $catalog = Join-Path $script:CompzeRoot '.claude-shared'
    if (Test-Path -LiteralPath $catalog) {
        $verifier = Join-Path $catalog 'git-scripts/verify-claude-symlinks.ps1'
        if (-not (Test-Path -LiteralPath $verifier -PathType Leaf)) { throw "The catalog is missing its verifier $verifier." }
        & $verifier
        return
    }

    $missing = 'This checkout has no .claude-shared. To attach the shared Claude rules and skills, run sh .claude/attach-shared-claude-config.sessionstart-hook.sh'
    if (-not $AllowMissingCatalog) { throw $missing }

    # Check HEAD even when a plain file has already been staged in place of a symlink.
    $entries = git -C $script:CompzeRoot -c core.quotePath=false ls-tree -r HEAD -- .claude
    if ($LASTEXITCODE -ne 0) { throw "Git could not list the committed symlinks under .claude." }
    foreach ($entry in $entries) {
        if ($entry -notmatch '^120000\s') { continue }
        $path = ($entry -split "`t", 2)[1]
        $item = Get-Item -LiteralPath (Join-Path $script:CompzeRoot $path) -Force -ErrorAction Ignore
        if (-not $item -or $item.LinkType -ne 'SymbolicLink') {
            throw "Git tracks $path as a symlink. Enable symlinks with git config core.symlinks true and restore the link from HEAD."
        }
    }
    Write-Warning $missing
}
