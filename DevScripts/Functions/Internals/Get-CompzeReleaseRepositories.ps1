# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-CompzeReleaseRepositories {
    <#
    .SYNOPSIS
    Gets the release repositories of Compze's packages: the repositories that build and release them, this one and those packages moved to, each with how it tags a release and where it keeps its changelogs

    .DESCRIPTION
    A package moves from Compze's repository to one of its own, as the DbPool family did on 2026-12-05, and then releases
    from there: its newer versions are built from that repository's commits, tagged by its scheme, and their changes are
    in its changelogs. A package's manifest names the repository that built the version, in its repository element's url,
    so a version is matched to its release repository by that url.

    What each knows:
    - Url: the repository on GitHub, as package manifests name it (without .git).
    - IsThisRepository: whether it is Compze's own repository, whose checkout DevScripts runs from.
    - GitDirectory: where DevScripts reads its files at a revision: this checkout for Compze's own; for each other, a bare
      clone in the temporary folder, which C-Get-CompzeUpgradeReport clones and fetches. Not in this checkout: a worktree
      holding another repository can't be removed until it is deleted.
    - PackageIds: the packages it releases now. $null for Compze's own: each package with a project under its src/.
    - ReleaseTag: the tag of a package version's release, {PackageId} and {Version} standing for the package's; $null for
      a repository that tags no releases.
    - ChangelogPaths: the files that hold a package's changes, from the repository root, {PackageId} standing for the
      package's. A version's changes are in one of them.
    - PackagesCheckedTogetherBy: the script, from the repository root, that checks the packages of a release against each
      other: a release whose build commit has it checked them; $null for a repository whose releases check none.
    - ReleaseChecks: what its releases check, as a sentence for C-Get-CompzeUpgradeReport.

    .OUTPUTS
    Objects with Name, Url, IsThisRepository, GitDirectory, PackageIds, ReleaseTag, ChangelogPaths,
    PackagesCheckedTogetherBy and ReleaseChecks
    #>
    [CmdletBinding()]
    param()

    function CloneDirectory([string]$Name) { return Join-Path ([System.IO.Path]::GetTempPath()) "compze-release-repositories/$Name.git" }

    return @(
        [PSCustomObject]@{
            Name                      = 'Compze'
            Url                       = 'https://github.com/mlidbom/Compze'
            IsThisRepository          = $true
            GitDirectory              = $script:CompzeRoot
            PackageIds                = $null
            ReleaseTag                = '{PackageId}/v{Version}'
            ChangelogPaths            = @('src/{PackageId}/CHANGELOG.md')
            # Its releases from 2026-11-12 on.
            PackagesCheckedTogetherBy = '.github/scripts/Invoke-PostReleaseBindingCheck.ps1'
            ReleaseChecks             = 'Compze checks the packages in each release together with the newest published versions of the packages it leaves behind'
        }
        [PSCustomObject]@{
            Name                      = 'Compze.DbPool'
            Url                       = 'https://github.com/mlidbom/Compze.DbPool'
            IsThisRepository          = $false
            GitDirectory              = CloneDirectory 'Compze.DbPool'
            PackageIds                = @('Compze.DbPool', 'Compze.DbPool.MicrosoftSql', 'Compze.DbPool.MySql', 'Compze.DbPool.PostgreSql', 'Compze.DbPool.Service', 'Compze.DbPool.ServiceClient', 'Compze.DbPool.Sqlite')
            # One tag for the family's release, from 0.14.0-alpha on: its packages are released together, at one version.
            ReleaseTag                = 'v{Version}'
            # The family's changelog, from 0.14.0-alpha on, and each package's history from before, when Compze released it.
            ChangelogPaths            = @('CHANGELOG.md', 'src/{PackageId}/CHANGELOG.md')
            PackagesCheckedTogetherBy = '.github/scripts/check_the_release.py'
            ReleaseChecks             = 'Compze.DbPool releases its packages together, at one version, each requiring the others at exactly that version, and checks no other Compze packages beside them'
        }
        [PSCustomObject]@{
            Name                      = 'Compze.Build.FlexRef'
            Url                       = 'https://github.com/mlidbom/Compze.Build.FlexRef'
            IsThisRepository          = $false
            GitDirectory              = CloneDirectory 'Compze.Build.FlexRef'
            PackageIds                = @('Compze.Build.FlexRef')
            ReleaseTag                = 'v{Version}'
            ChangelogPaths            = @('CHANGELOG.md')
            PackagesCheckedTogetherBy = $null
            ReleaseChecks             = 'Compze.Build.FlexRef checks no other Compze packages beside its own'
        }
        [PSCustomObject]@{
            Name                      = 'Compze.Build.InternalizedSourceReferences'
            Url                       = 'https://github.com/mlidbom/Compze.Build.InternalizedSourceReferences'
            IsThisRepository          = $false
            GitDirectory              = CloneDirectory 'Compze.Build.InternalizedSourceReferences'
            PackageIds                = @('Compze.Build.InternalizedSourceReferences')
            ReleaseTag                = $null
            ChangelogPaths            = @()
            PackagesCheckedTogetherBy = $null
            ReleaseChecks             = 'Compze.Build.InternalizedSourceReferences checks no other Compze packages beside its own'
        }
    )
}
