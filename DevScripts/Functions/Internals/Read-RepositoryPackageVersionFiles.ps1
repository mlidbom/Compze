# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Read-RepositoryPackageVersionFiles {
    <#
    .SYNOPSIS
    Reads the files of the git repository holding a solution that name package versions: each Directory.Packages.props and each sproj, whether the solution contains it or not

    .DESCRIPTION
    The files are those git lists: tracked, or untracked and not ignored. So what the repository's build ignores, such as
    bin and obj, is left out, and so is a worktree nested in the repository, which git lists as a folder, not as files.

    .PARAMETER SolutionPath
    A solution file in the repository.

    .OUTPUTS
    An object with:
    - RepositoryRoot: the repository's root folder.
    - PackagesProps: each Directory.Packages.props, an object with Path; Name, its path from the repository root, with
      forward slashes; and PackageVersions, package id to the version its PackageVersion item names, as written, which may
      name an MSBuild property.
    - Sprojs: each sproj, an object with Path, Name and PackageReferences: package id to the version its PackageReference
      item names, its VersionOverride or its Version, as written; $null for one that names none, as under central package
      management, where a Directory.Packages.props names it.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$SolutionPath
    )

    $solutionDirectory = Split-Path -Parent (Resolve-Path -LiteralPath $SolutionPath).Path
    $repositoryRoot = git -C $solutionDirectory rev-parse --show-toplevel 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Finding the git repository that holds $SolutionPath failed:`n$repositoryRoot" }
    $repositoryRoot = [System.IO.Path]::GetFullPath($repositoryRoot)
    $listing = git -C $repositoryRoot ls-files --cached --others --exclude-standard 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Listing the files of the repository $repositoryRoot failed:`n$($listing -join "`n")" }
    # --cached lists a tracked file deleted from the working tree too.
    $files = @($listing | Where-Object { $_ -match '(^|/)Directory\.Packages\.props$' -or $_ -match '\.\w*proj$' } |
               ForEach-Object { [PSCustomObject]@{ Name = $_; Path = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $_)) } } |
               Where-Object { Test-Path -LiteralPath $_.Path -PathType Leaf })

    return [PSCustomObject]@{
        RepositoryRoot = $repositoryRoot
        PackagesProps  = @($files | Where-Object { $_.Name -match '(^|/)Directory\.Packages\.props$' } | ForEach-Object {
            [PSCustomObject]@{ Path = $_.Path; Name = $_.Name; PackageVersions = ReadNamedVersions $_.Path 'PackageVersion' }
        })
        Sprojs         = @($files | Where-Object { $_.Name -match '\.\w*proj$' } | ForEach-Object {
            [PSCustomObject]@{ Path = $_.Path; Name = $_.Name; PackageReferences = ReadNamedVersions $_.Path 'PackageReference' }
        })
    }
}

function ReadNamedVersions([string]$Path, [string]$ItemType) {
    # Package id to the version each item of the type names, as an attribute or a child element: VersionOverride before
    # Version, as NuGet takes it; $null for one that names none. Matched by local name, so that a project in MSBuild's old
    # XML namespace is read too.
    [xml]$document = Get-Content -LiteralPath $Path -Raw
    $versions = @{}
    foreach ($item in @($document.SelectNodes("//*[local-name()='$ItemType'][@Include or @Update]"))) {
        $packageId = if ($item.HasAttribute('Include')) { $item.GetAttribute('Include') } else { $item.GetAttribute('Update') }
        $versions[$packageId.Trim()] = @(foreach ($name in 'VersionOverride', 'Version') {
            if ($item.HasAttribute($name)) { $item.GetAttribute($name) }
            $element = $item.SelectSingleNode("*[local-name()='$name']")
            if ($element) { $element.InnerText.Trim() }
        }) | Select-Object -First 1
    }
    return $versions
}
