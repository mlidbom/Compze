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
      clone in the temporary folder, which C-Get-CompzeUpgradeReport clones from Url and fetches. Not in this checkout: a
      worktree holding another repository can't be removed until it is deleted. The release scripts' specifications point
      git at stand-ins for these repositories, with git's url.<base>.insteadOf (ReleaseScripts.Specifications'
      GitHubStandIn).
    - ReleaseDownloadsUrl: where its GitHub releases serve their assets, as <ReleaseDownloadsUrl>/<release tag>/<asset>:
      GitHub's, or, when COMPZE_GITHUB_STAND_IN names one, the server that stands in for GitHub, as the release scripts'
      specifications serve one, so that their scenarios never reach GitHub.
    - PackageIds: the packages it releases now. $null for Compze's own: each package with a project under its src/.
    - ReleaseTag: the tag of a package version's release, {PackageId} and {Version} standing for the package's, and
      {ReleaseFamily} for the release family it is released in; $null for a repository that tags no releases.
    - ReleaseFamilies: package id to the release family it is released in, for a repository that releases its packages in
      families, each at a version of its own; $null for one that doesn't.
    - ChangelogPaths: the files that hold a package's changes, from the repository root, {PackageId} standing for the
      package's. A version's changes are in one of them.
    - PackagesCheckedTogetherBy: the script, from the repository root, that checks the packages of a release against each
      other: a release whose build commit has it checked them; $null for a repository whose releases check none.
    - BindingCheckedVersionsAsset: the asset of a release's GitHub release that records the versions its binding check
      checked: a JSON object whose thisRelease maps each package of the release to its version, and whose published maps
      each other Compze package checked beside them to the version checked. $null for a repository whose releases
      record none. A release made before its repository recorded them has no such asset.
    - ReleaseChecks: what its releases check, as a sentence for C-Get-CompzeUpgradeReport.

    .OUTPUTS
    Objects with Name, Url, IsThisRepository, GitDirectory, ReleaseDownloadsUrl, PackageIds, ReleaseTag, ReleaseFamilies,
    ChangelogPaths, PackagesCheckedTogetherBy, BindingCheckedVersionsAsset and ReleaseChecks
    #>
    [CmdletBinding()]
    param()

    function CloneDirectory([string]$Name) { return Join-Path ([System.IO.Path]::GetTempPath()) "compze-release-repositories/$Name.git" }

    $gitHub = 'https://github.com'
    $gitHubOrItsStandIn = if ($env:COMPZE_GITHUB_STAND_IN) { $env:COMPZE_GITHUB_STAND_IN.TrimEnd('/') } else { $gitHub }
    function ReleaseDownloadsUrl([string]$Url) { return "$($gitHubOrItsStandIn)$($Url.Substring($gitHub.Length))/releases/download" }

    # The release families of Compze.Utilities: package id to the family it is released in, named after its lead package.
    $utilitiesReleaseFamilies = @{
        'Compze.Contracts'              = 'Compze.Contracts'
        'Compze.Unit'                   = 'Compze.Unit'
        'Compze.Underscore'             = 'Compze.Underscore'
        'Compze.xUnit'                  = 'Compze.xUnit'
        'Compze.xUnitBDD'               = 'Compze.xUnit'
        'Compze.xUnitMatrix'            = 'Compze.xUnit'
        'Compze.Must'                   = 'Compze.Must'
        'Compze.SystemCE'               = 'Compze.SystemCE'
        'Compze.Threading'              = 'Compze.Threading'
        'Compze.Threading.Interprocess' = 'Compze.Threading'
        'Compze.Threading.Testing'      = 'Compze.Threading'
    }

    $repositories = @(
        [PSCustomObject]@{
            Name                        = 'Compze'
            Url                         = 'https://github.com/mlidbom/Compze'
            IsThisRepository            = $true
            GitDirectory                = $script:CompzeRoot
            PackageIds                  = $null
            ReleaseTag                  = '{PackageId}/v{Version}'
            ReleaseFamilies             = $null
            ChangelogPaths              = @('src/{PackageId}/CHANGELOG.md')
            # Its releases from 2026-11-12 on.
            PackagesCheckedTogetherBy   = '.github/scripts/Invoke-PostReleaseBindingCheck.ps1'
            BindingCheckedVersionsAsset = $null
            ReleaseChecks               = 'Compze checks the packages in each release together with the newest published versions of the packages it leaves behind'
        }
        [PSCustomObject]@{
            Name                        = 'Compze.DbPool'
            Url                         = 'https://github.com/mlidbom/Compze.DbPool'
            IsThisRepository            = $false
            GitDirectory                = CloneDirectory 'Compze.DbPool'
            PackageIds                  = @('Compze.DbPool', 'Compze.DbPool.MicrosoftSql', 'Compze.DbPool.MySql', 'Compze.DbPool.PostgreSql', 'Compze.DbPool.Service', 'Compze.DbPool.ServiceClient', 'Compze.DbPool.Sqlite')
            # One tag for the family's release, from 0.14.0-alpha on: its packages are released together, at one version.
            ReleaseTag                  = 'v{Version}'
            ReleaseFamilies             = $null
            # The family's changelog, from 0.14.0-alpha on, and each package's history from before, when Compze released it.
            ChangelogPaths              = @('CHANGELOG.md', 'src/{PackageId}/CHANGELOG.md')
            PackagesCheckedTogetherBy   = '.github/scripts/check_the_release.py'
            BindingCheckedVersionsAsset = $null
            ReleaseChecks               = 'Compze.DbPool releases its packages together, at one version, each requiring the others at exactly that version, and checks no other Compze packages beside them'
        }
        [PSCustomObject]@{
            Name                        = 'Compze.Utilities'
            Url                         = 'https://github.com/mlidbom/Compze.Utilities'
            IsThisRepository            = $false
            GitDirectory                = CloneDirectory 'Compze.Utilities'
            PackageIds                  = @($utilitiesReleaseFamilies.Keys | Sort-Object)
            # Each family's packages are released together, at one version, from the first release there on, 2026-12-05.
            ReleaseTag                  = '{ReleaseFamily}/v{Version}'
            ReleaseFamilies             = $utilitiesReleaseFamilies
            # Each package's own, as when Compze released it.
            ChangelogPaths              = @('src/{PackageId}/CHANGELOG.md')
            PackagesCheckedTogetherBy   = '.github/scripts/binding_check.py'
            BindingCheckedVersionsAsset = 'binding-checked-versions.json'
            ReleaseChecks               = 'Compze.Utilities checks each family it releases together with the newest published versions of the other Compze packages'
        }
        [PSCustomObject]@{
            Name                        = 'Compze.Build.FlexRef'
            Url                         = 'https://github.com/mlidbom/Compze.Build.FlexRef'
            IsThisRepository            = $false
            GitDirectory                = CloneDirectory 'Compze.Build.FlexRef'
            PackageIds                  = @('Compze.Build.FlexRef')
            ReleaseTag                  = 'v{Version}'
            ReleaseFamilies             = $null
            ChangelogPaths              = @('CHANGELOG.md')
            PackagesCheckedTogetherBy   = $null
            BindingCheckedVersionsAsset = $null
            ReleaseChecks               = 'Compze.Build.FlexRef checks no other Compze packages beside its own'
        }
        [PSCustomObject]@{
            Name                        = 'Compze.Build.InternalizedSourceReferences'
            Url                         = 'https://github.com/mlidbom/Compze.Build.InternalizedSourceReferences'
            IsThisRepository            = $false
            GitDirectory                = CloneDirectory 'Compze.Build.InternalizedSourceReferences'
            PackageIds                  = @('Compze.Build.InternalizedSourceReferences')
            ReleaseTag                  = $null
            ReleaseFamilies             = $null
            ChangelogPaths              = @()
            PackagesCheckedTogetherBy   = $null
            BindingCheckedVersionsAsset = $null
            ReleaseChecks               = 'Compze.Build.InternalizedSourceReferences checks no other Compze packages beside its own'
        }
    )
    foreach ($repository in $repositories) { $repository | Add-Member -NotePropertyName ReleaseDownloadsUrl -NotePropertyValue (ReleaseDownloadsUrl $repository.Url) }
    return $repositories
}
