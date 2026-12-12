# Git supplies the tracked and unignored files. With an explicit solution, dotnet supplies its membership for
# both .sln and .slnx. A Directory.Packages.props applies to the sprojs below it up to the next such file.
function Read-PackageUpgradeFiles([string]$RepositoryRoot, [string]$SolutionPath) {
    function GetSolutionProjectPaths {
        $listing = dotnet sln $solutionPath list
        if ($LASTEXITCODE -ne 0) { throw "C-Upgrade-CompzePackages: listing the projects in $solutionPath failed." }
        $folder = Split-Path -Parent $solutionPath
        foreach ($project in $listing | Where-Object { $_ -match '\.\w*proj$' }) {
            [IO.Path]::GetFullPath($project.Replace('\', '/'), $folder)
        }
    }

    function FindCentralPackageFile([string]$ProjectPath) {
        for ($folder = [IO.Path]::GetDirectoryName($ProjectPath); $folder; $folder = [IO.Path]::GetDirectoryName($folder)) {
            if ($centralFilesByFolder.ContainsKey($folder)) { return $centralFilesByFolder[$folder] }
        }
    }

    $listing = @(git -c core.quotepath=off -C $repositoryRoot ls-files --cached --others --exclude-standard)
    if ($LASTEXITCODE -ne 0) { throw "C-Upgrade-CompzePackages: listing the files of $repositoryRoot failed." }
    $pathComparer = if ($IsWindows) { [StringComparer]::OrdinalIgnoreCase } else { [StringComparer]::Ordinal }
    $centralFilesByFolder = [Collections.Generic.Dictionary[string,string]]::new($pathComparer)
    foreach ($name in $listing -match '(^|/)Directory\.Packages\.props$') {
        $path = Join-Path $repositoryRoot $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { $centralFilesByFolder[(Split-Path -Parent $path)] = $name }
    }
    $projectPaths = @($listing -match '\.\w*proj$' | ForEach-Object { Join-Path $repositoryRoot $_ } | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf })
    $selectedPaths = [Collections.Generic.HashSet[string]]::new($pathComparer)
    if ($SolutionPath) { $selectedPaths.UnionWith([string[]]@(GetSolutionProjectPaths)) }
    else { $selectedPaths.UnionWith([string[]]$projectPaths) }
    $centralFileNames = @(if ($SolutionPath) { $selectedPaths | ForEach-Object { FindCentralPackageFile $_ } | Sort-Object -Unique } else { $centralFilesByFolder.Values })
    $packagesPropsFiles = @(foreach ($name in $centralFileNames) { Read-UpgradePackageFile (Join-Path $repositoryRoot $name) $name 'PackageVersion' })

    # A central file can also supply projects outside the solution. Read their references so that any retired
    # package they still use keeps its version in the shared file. Only selected, centrally versioned projects are edited.
    $centralVersionsStillUsed = @{}
    foreach ($name in $centralFileNames) { $centralVersionsStillUsed[$name] = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase) }
    $sprojs = @(foreach ($path in $projectPaths) {
        $central = FindCentralPackageFile $path
        $selected = $selectedPaths.Contains($path)
        if (-not $selected -and $central -notin $centralFileNames) { continue }
        $file = Read-UpgradePackageFile $path ([IO.Path]::GetRelativePath($repositoryRoot, $path).Replace('\', '/')) 'PackageReference'
        $referencesWithOwnVersion = @($file.Items | Where-Object VersionNode)
        if ($selected -and -not $referencesWithOwnVersion.Count) {
            $file | Add-Member -NotePropertyName CentralFile -NotePropertyValue $central
            $file
        } elseif ($central -in $centralFileNames) {
            foreach ($item in $file.Items | Where-Object { -not $_.VersionNode }) { $null = $centralVersionsStillUsed[$central].Add($item.PackageId) }
        }
    })
    [PSCustomObject]@{ Projects = $sprojs; CentralFiles = $packagesPropsFiles; CentralVersionsStillUsed = $centralVersionsStillUsed }
}
