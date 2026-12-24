# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function C-Export-ProjectsWithHistory {
    <#
    .SYNOPSIS
    Copies projects, with their git history and their packages' release tags, into a repository of their own: a new one, or one that already holds others moved before them

    .DESCRIPTION
    The first half of moving projects out of Compze, as the DbPool family moved to Compze.DbPool and the utilities to
    Compze.Utilities. Compze is left as it is: once the destination releases the packages, Compze deletes the projects and
    takes the packages instead.

    1. Clones the branch, by default this checkout's, into the temporary folder, and rewrites the clone with git filter-repo
       to the moved files: the folders of the projects, and the other paths given. Their history comes along, with the
       history of each path a moved file had before a rename brought it to where it is, followed back through every rename.
    2. Gives each moved package a release tag of its own, <package id>/v<version>, at every release that published it: since
       0.101.0-alpha Compze tags a release once, v<version>, for all of its packages. Preserves the tags the packages have
       already, those of their former package ids given by -FormerPackageId too, and deletes Compze's others.
    3. Into the destination:
       - A folder that doesn't exist becomes the repository, on the branch main, with no remote.
       - An existing repository gets the rewritten history merged into its current branch, as an unrelated history, with
         the tags. Its working tree must be clean.
    4. Rewrites the references of every project in the destination, in a commit of its own: a ProjectReference to a
       project the destination doesn't hold becomes a PackageReference at the version -PackageVersion gives it, and a
       PackageReference to a package whose project has just arrived becomes a ProjectReference.

    Fails, changing nothing, when a moved project references a packable project that the destination won't hold and that
    -PackageVersion gives no version, and names both. Warns of each reference to a project that isn't packable, and that the
    destination won't hold: it leads nowhere there, and is yours to replace.

    Nothing is pushed. Needs git filter-repo: pip install git-filter-repo.

    .PARAMETER Project
    The projects that move, by name: each project's folder moves whole.

    .PARAMETER Path
    Other files and folders that move, relative to the repository root.

    .PARAMETER Destination
    The destination repository's folder.

    .PARAMETER PackageVersion
    Package id to version, for each package the moved projects reference whose project the destination doesn't hold.

    .PARAMETER FormerPackageId
    Package ids the moved projects' packages were released under before a rename, whose release tags come along too.

    .PARAMETER Branch
    The branch to copy from. Defaults to this checkout's.

    .EXAMPLE
    C-Export-ProjectsWithHistory -Project Compze.Contracts, Compze.Contracts.Specifications -Destination $destinationCheckout -PackageVersion @{ 'Compze.Must' = '0.12.1-alpha' }
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory)][string[]]$Project,
        [string[]]$Path = @(),
        [Parameter(Mandatory)][string]$Destination,
        [hashtable]$PackageVersion = @{},
        [string[]]$FormerPackageId = @(),
        [string]$Branch
    )

    $ErrorActionPreference = 'Stop'
    Set-StrictMode -Version Latest

    # Not named Git: a function of that name would be what & git calls, itself, without end.
    function Invoke-RepositoryGit([string]$Repository) {
        $output = & git -c core.quotepath=false -C $Repository @args
        if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed in $Repository with exit code $LASTEXITCODE." }
        return $output
    }

    function Get-ProjectFolder([string]$ProjectName) {
        $projectFile = @(Get-CsprojFiles -Path $script:CompzeRoot -Filter "$ProjectName.csproj")
        if ($projectFile.Count -ne 1) { throw "Found $($projectFile.Count) project files named $ProjectName.csproj: give the name of exactly one project." }
        return [IO.Path]::GetRelativePath($script:CompzeRoot, $projectFile[0].DirectoryName).Replace('\', '/')
    }

    function Get-PreviousExportPaths([string]$Repository, [string[]]$MovingPaths) {
        # Without a rename limit, git skips rename detection in a commit that changes more than a thousand files.
        $renamesFromElsewhere = @(Invoke-RepositoryGit $Repository -c diff.renameLimit=0 log '--format=' --name-status -M --diff-filter=R |
                                      ForEach-Object { $fields = $_.Split("`t"); if ($fields.Count -eq 3) { [PSCustomObject]@{ Old = $fields[1]; New = $fields[2] } } } |
                                      Where-Object { -not (Test-PathInFolders $_.Old $MovingPaths) })
        $earlier = [Collections.Generic.HashSet[string]]::new()
        do {
            $found = @($renamesFromElsewhere | Where-Object { ((Test-PathInFolders $_.New $MovingPaths) -or $earlier.Contains($_.New)) -and -not $earlier.Contains($_.Old) })
            foreach ($rename in $found) { [void]$earlier.Add($rename.Old) }
        } while ($found.Count -gt 0)
        return @($earlier)
    }

    function Test-PathInFolders([string]$FilePath, [string[]]$Folders) {
        foreach ($folder in $Folders) { if ($FilePath -eq $folder -or $FilePath.StartsWith("$folder/")) { return $true } }
        return $false
    }

    function Add-PackageReleaseTags([string]$Repository, [string[]]$PackageIds) {
        $packageTags = @(Invoke-RepositoryGit $Repository tag --list '*/v*')
        foreach ($releaseTag in @(Invoke-RepositoryGit $Repository tag --list 'v*')) {
            $releasedPackageIds = @(Invoke-RepositoryGit $Repository ls-tree '-r' '--name-only' $releaseTag src |
                                        Where-Object { $_.EndsWith('.csproj') } |
                                        ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) } |
                                        Where-Object { $PackageIds -contains $_ })
            foreach ($packageId in $releasedPackageIds) {
                if ($packageTags -notcontains "$packageId/$releaseTag") { Invoke-RepositoryGit $Repository tag "$packageId/$releaseTag" $releaseTag | Out-Null }
            }
        }
    }

    $Destination = [IO.Path]::GetFullPath($Destination)
    $destinationExists = Test-Path $Destination
    if ($destinationExists -and (Invoke-RepositoryGit $Destination status --porcelain)) { throw "$Destination has uncommitted changes: commit or remove them first." }
    if (-not $Branch) { $Branch = Invoke-RepositoryGit $script:CompzeRoot rev-parse --abbrev-ref HEAD }

    $projectFolders = @($Project | ForEach-Object { Get-ProjectFolder $_ })
    $movingPaths = @($projectFolders) + @($Path | ForEach-Object { $_.Replace('\', '/').TrimEnd('/') })

    # Check that -PackageVersion supplies every version the rewritten references require before moving files.
    $postExportProjects = @($Project) + @(if ($destinationExists) { Get-CsprojFiles -Path $Destination | ForEach-Object BaseName })
    $movingProjectFiles = @($projectFolders | ForEach-Object { Get-CsprojFiles -Path (Join-Path $script:CompzeRoot $_) } | ForEach-Object FullName)
    $referencesWithoutTarget = @(Get-ReferencesWithoutTarget -PackageVersion $PackageVersion -ProjectFile $movingProjectFiles -LocalProject $postExportProjects)
    $missingVersions = @($referencesWithoutTarget | Where-Object IsPackable)
    if ($missingVersions.Count -gt 0) {
        throw "Give -PackageVersion a version for each of these packages, whose projects $Destination won't hold:`n  $(@($missingVersions | ForEach-Object Description) -join "`n  ")"
    }
    foreach ($reference in $referencesWithoutTarget) { Write-Warning "A reference leads nowhere in ${Destination}, which won't hold the project, and no package can replace it: $($reference.Description)." }

    $workFolder = Join-Path $env:TEMP "compze-export-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Path $workFolder | Out-Null
    try {
        $clone = Join-Path $workFolder 'clone'
        & git clone --quiet --no-local --single-branch --branch $Branch $script:CompzeRoot $clone
        if ($LASTEXITCODE -ne 0) { throw "Cloning $Branch of $($script:CompzeRoot) failed." }

        $pathsFile = Join-Path $workFolder 'paths.txt'
        $allPaths = @($movingPaths) + @(Get-PreviousExportPaths $clone $movingPaths)
        [IO.File]::WriteAllLines($pathsFile, [string[]]$allPaths)
        Push-Location $clone
        try {
            & python -m git_filter_repo --quiet --paths-from-file $pathsFile
            if ($LASTEXITCODE -ne 0) { throw "git filter-repo failed with exit code $LASTEXITCODE." }
        } finally { Pop-Location }

        $exportedPackageIds = @($Project) + @($FormerPackageId)
        Add-PackageReleaseTags $clone $exportedPackageIds
        $otherTags = @(Invoke-RepositoryGit $clone tag --list | Where-Object { $exportedPackageIds -notcontains $_.Split('/')[0] })
        for ($first = 0; $first -lt $otherTags.Count; $first += 200) {
            Invoke-RepositoryGit $clone tag --delete @($otherTags[$first..([math]::Min($first + 199, $otherTags.Count - 1))]) | Out-Null
        }

        if (-not $destinationExists) {
            Invoke-RepositoryGit $clone branch -m main | Out-Null
            if ((Invoke-RepositoryGit $clone remote) -contains 'origin') { Invoke-RepositoryGit $clone remote remove origin }
            Move-Item -LiteralPath $clone -Destination $Destination
        } else {
            Invoke-RepositoryGit $Destination fetch --quiet --no-tags $clone "+refs/heads/${Branch}:refs/compze-export/moved" | Out-Null
            Invoke-RepositoryGit $Destination fetch --quiet $clone 'refs/tags/*:refs/tags/*' | Out-Null
            Invoke-RepositoryGit $Destination merge --quiet --allow-unrelated-histories --no-ff -m "Bring $($Project -join ', ') from Compze, with their history" refs/compze-export/moved | Out-Null
            Invoke-RepositoryGit $Destination update-ref -d refs/compze-export/moved | Out-Null
        }
    } finally {
        if (Test-Path $workFolder) { Remove-Item -LiteralPath $workFolder -Recurse -Force }
    }

    $destinationProjects = @{}
    foreach ($projectFile in @(Get-CsprojFiles -Path $Destination)) { $destinationProjects[$projectFile.BaseName] = $projectFile.FullName }
    $versionOfPackagesFromElsewhere = @{}
    foreach ($packageId in $PackageVersion.Keys) { if (-not $destinationProjects.ContainsKey($packageId)) { $versionOfPackagesFromElsewhere[$packageId] = $PackageVersion[$packageId] } }
    $changed = @($destinationProjects.Values | Where-Object { Convert-ProjectFileReferences -ProjectFile $_ -PackageVersion $versionOfPackagesFromElsewhere -RepositoryProjects $destinationProjects })
    if ($changed.Count -gt 0) {
        Invoke-RepositoryGit $Destination add --all | Out-Null
        Invoke-RepositoryGit $Destination commit --quiet -m "Reference this repository's projects as projects, and the other packages at a version" -m "Project references to projects this repository doesn't hold, and package references to projects that have just arrived." | Out-Null
    }
}
