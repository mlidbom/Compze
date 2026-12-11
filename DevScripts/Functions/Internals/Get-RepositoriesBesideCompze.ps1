# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Get-RepositoriesBesideCompze {
    <#
    .SYNOPSIS
    The repositories on this machine that may use Compze's packages: the main checkouts beside Compze's main checkout, and the one in ~/.claude

    .DESCRIPTION
    Each git repository whose main checkout is a folder beside Compze's main checkout, such as C:\Dev\Deskmancer beside
    C:\Dev\Compze, and the tooling's, ~/.claude. A worktree is left out, as is a folder of worktrees: its repository's main
    checkout is listed, and listing a worktree too would count the repository twice. Compze's own main checkout is left
    out. Whether a repository uses Compze's packages is for the caller to find out.

    .OUTPUTS
    The repositories' root folders, as full paths.
    #>
    [CmdletBinding()]
    param()

    $commonGitDirectory = git -C $script:CompzeRoot rev-parse --path-format=absolute --git-common-dir
    $mainCheckout = (Resolve-Path (Split-Path -Parent $commonGitDirectory)).Path
    Get-ChildItem -Directory (Split-Path -Parent $mainCheckout) |
        Where-Object { $_.FullName -ne $mainCheckout -and (Test-Path -PathType Container (Join-Path $_.FullName '.git')) } |
        ForEach-Object { $_.FullName }
    $tooling = Join-Path $HOME '.claude'
    if (Test-Path -PathType Container (Join-Path $tooling '.git')) { $tooling }
}
