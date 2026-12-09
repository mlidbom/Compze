# Shipped dependencies: what a package declares to its consumers that it depends on, in its nuspec. A package ships them as
# surely as its files. Compze.Sql.Testing once had nothing to release but a raised Compze.DbPool dependency, whose version
# CompzePackagesFromOtherRepositories.props sets for every project: its own files hadn't changed. So a change to them is an
# unreleased change too (UnreleasedChanges.ps1).
#
# They are read from MSBuild's evaluation of the package's project at a revision, with that revision's build-wide files,
# such as Directory.Build.props and CompzePackagesFromOtherRepositories.props. For each target framework: the framework,
# the PackageReference items, the FrameworkReference items, but those the SDK defines implicitly and the PackageReferences
# whose PrivateAssets are all, which pack leaves out of the nuspec, and the ProjectReference items, each with the version
# its project file states, which pack gives the dependency, but those whose PrivateAssets are all, which pack leaves out too.
#
# A dependency that a ProjectReference gives at both revisions isn't compared: its version is the referenced package's
# own, which that package's release raises, and a release of one package changes no other. One that a ProjectReference
# gives at the revision and a PackageReference at HEAD, as when Compze took Compze.Threading as a package from another
# repository instead of as a project of its own, is compared with the version the ProjectReference gave as the project
# left: what its project file stated at the last revision that has it. The releases of the referenced package raised the
# version until then, which changed no other package; since then, the PackageReference's version is the package's own.
#
# A revision is evaluated without checking it out: its MSBuild files, each .props and .targets file and the project files
# under src, are extracted into a folder under the temporary folder. One MSBuild run evaluates every package asked about, at
# every revision asked about. It needs dotnet; it restores and builds nothing.
#
# The functions read the clone of the repository that this file is in. DevScripts dot-sources this file into an
# interactive PowerShell session, so nothing in it may call exit.

$RepositoryRoot = git -C $PSScriptRoot rev-parse --show-toplevel

function GetShippedDependencyChangesSince($RevisionOfEachPackage) {
    # How each package's shipped dependencies changed between a revision and HEAD. $RevisionOfEachPackage is a hashtable from
    # each package's id to the revision to compare HEAD with. A hashtable from the id of each package whose shipped
    # dependencies changed to its changes, each with TargetFramework, Kind, Dependency, Was and Now: what the package
    # required of the dependency at the revision, and at HEAD; $null when it didn't depend on it.
    $changes = @{}
    if ($RevisionOfEachPackage.Count -eq 0) { return $changes }
    $head = git -C $RepositoryRoot rev-parse HEAD
    $packagesAtRevisions = @(foreach ($packageId in $RevisionOfEachPackage.Keys) {
        [PSCustomObject]@{ PackageId = $packageId; Revision = $RevisionOfEachPackage[$packageId] }
        [PSCustomObject]@{ PackageId = $packageId; Revision = $head }
    })
    $shippedDependencies = ReadShippedDependencies $packagesAtRevisions
    foreach ($packageId in $RevisionOfEachPackage.Keys) {
        $was = $shippedDependencies["$($RevisionOfEachPackage[$packageId]) $packageId"]
        $now = $shippedDependencies["$head $packageId"]
        $packageChanges = @(CompareShippedDependencies $was $now)
        if ($packageChanges.Count -gt 0) { $changes[$packageId] = $packageChanges }
    }
    return $changes
}

function FormatShippedDependencyChange($Change) {
    # A change to a shipped dependency, as a line for a person to read, such as
    # "dependency on Compze.DbPool for net11.0: 0.18.0-alpha, was 0.16.0-alpha".
    $dependency = switch ($Change.Kind) {
        'TargetFramework' { "target framework $($Change.TargetFramework)" }
        'FrameworkReference' { "dependency on the shared framework $($Change.Dependency) for $($Change.TargetFramework)" }
        default { "dependency on $($Change.Dependency) for $($Change.TargetFramework)" }
    }
    $now = if ($null -eq $Change.Now) { 'none' } else { $Change.Now }
    $was = if ($null -eq $Change.Was) { 'none' } else { $Change.Was }
    return "$($dependency): $now, was $was"
}

function CompareShippedDependencies($Before, $After) {
    # The changes between two sets of a package's shipped dependencies, ordered by target framework and dependency. A
    # dependency that a ProjectReference gives in both sets isn't compared: its version is the referenced package's own.
    # One that a ProjectReference gives before and a PackageReference after is compared with the version the
    # ProjectReference gave as the project left.
    foreach ($key in @(@($Before.Keys) + @($After.Keys) | Sort-Object -Unique)) {
        $dependencyBefore = if ($Before.Contains($key)) { $Before[$key] } else { $null }
        $dependencyAfter = if ($After.Contains($key)) { $After[$key] } else { $null }
        $referencedAsAProjectBefore = $dependencyBefore -and $dependencyBefore.Kind -eq 'ProjectReference'
        if ($referencedAsAProjectBefore -and $dependencyAfter -and $dependencyAfter.Kind -eq 'ProjectReference') { continue }
        $wasRequirement = if (-not $dependencyBefore) { $null }
                          elseif ($referencedAsAProjectBefore -and $dependencyAfter) { VersionOfTheProjectAsItLeft $dependencyBefore.Dependency }
                          else { $dependencyBefore.Requirement }
        $nowRequirement = if ($dependencyAfter) { $dependencyAfter.Requirement } else { $null }
        if ($wasRequirement -ceq $nowRequirement) { continue }
        $dependency = if ($dependencyAfter) { $dependencyAfter } else { $dependencyBefore }
        [PSCustomObject]@{
            TargetFramework = $dependency.TargetFramework
            Kind            = $dependency.Kind
            Dependency      = $dependency.Dependency
            Was             = $wasRequirement
            Now             = $nowRequirement
        }
    }
}

function VersionOfTheProjectAsItLeft([string]$Project) {
    # The version that a ProjectReference to the project, a package's under src, gave the dependency as the project left
    # the repository: what its project file stated at the last revision that has it, HEAD or the parent of the commit that
    # removed it.
    $projectFile = "src/$Project/$Project.csproj"
    git -C $RepositoryRoot cat-file -e "HEAD:$projectFile" 2>$null
    $lastRevisionWithIt = if ($LASTEXITCODE -eq 0) { 'HEAD' } else { "$(git -C $RepositoryRoot log -1 --format=%H HEAD -- $projectFile)^1" }
    $projectFileContent = @(git -C $RepositoryRoot show "$($lastRevisionWithIt):$projectFile") -join "`n"
    if ($LASTEXITCODE -ne 0) { throw "Can't read $projectFile at $lastRevisionWithIt, the last revision that has it." }
    return VersionStatedIn $projectFileContent "$projectFile at $lastRevisionWithIt"
}

function VersionStatedIn([string]$ProjectFileContent, [string]$ProjectFileDescription) {
    # The version of the package that a project file states, which a ProjectReference to it gives the dependency.
    $version = [regex]::Match($ProjectFileContent, '<Version>([^<]+)</Version>')
    if (-not $version.Success) { throw "Can't tell the version of the package of $($ProjectFileDescription): it states none." }
    return $version.Groups[1].Value
}

function ReadShippedDependencies($PackagesAtRevisions) {
    # The shipped dependencies of each package, PackageId, at each revision, Revision: a hashtable from
    # "<revision> <PackageId>" to an ordered hashtable from each dependency's Key to the dependency
    # (ConvertFromShippedDependencyItem).
    $temporaryFolder = Join-Path ([System.IO.Path]::GetTempPath()) "compze-shipped-dependencies-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Path $temporaryFolder | Out-Null
    try {
        # Released together, many packages' release tags name the same commit, which is extracted once.
        $revisions = @($PackagesAtRevisions | ForEach-Object Revision | Sort-Object -Unique)
        $commits = @(git -C $RepositoryRoot rev-parse @($revisions | ForEach-Object { "$_^{commit}" }))
        if ($LASTEXITCODE -ne 0) { throw "Can't find the commits of these revisions: $($revisions -join ', ')." }
        $treeOfEachCommit = @{}
        $treeOfEachRevision = @{}
        for ($index = 0; $index -lt $revisions.Count; $index++) {
            if (-not $treeOfEachCommit.ContainsKey($commits[$index])) {
                $treeOfEachCommit[$commits[$index]] = ExtractMSBuildFilesAt $commits[$index] (Join-Path $temporaryFolder $treeOfEachCommit.Count)
            }
            $treeOfEachRevision[$revisions[$index]] = $treeOfEachCommit[$commits[$index]]
        }
        $projectOfEachPackageAtRevision = @{}
        foreach ($packageAtRevision in $PackagesAtRevisions) {
            $projectFile = "src/$($packageAtRevision.PackageId)/$($packageAtRevision.PackageId).csproj"
            $project = [System.IO.Path]::GetFullPath((Join-Path $treeOfEachRevision[$packageAtRevision.Revision] $projectFile))
            if (-not (Test-Path -LiteralPath $project)) { throw "Can't read the shipped dependencies of $($packageAtRevision.PackageId) at $($packageAtRevision.Revision): it has no $projectFile." }
            $projectOfEachPackageAtRevision["$($packageAtRevision.Revision) $($packageAtRevision.PackageId)"] = $project
        }

        $dependenciesOfEachProject = @{}
        foreach ($project in $projectOfEachPackageAtRevision.Values) { $dependenciesOfEachProject[$project] = [ordered]@{} }
        foreach ($item in @(EvaluateShippedDependencies @($dependenciesOfEachProject.Keys) $temporaryFolder)) {
            $dependency = ConvertFromShippedDependencyItem $item
            $dependenciesOfEachProject[[System.IO.Path]::GetFullPath($item.MSBuildSourceProjectFile)][$dependency.Key] = $dependency
        }
        $unevaluated = @($dependenciesOfEachProject.Keys | Where-Object { $dependenciesOfEachProject[$_].Count -eq 0 })
        if ($unevaluated.Count -gt 0) { throw "MSBuild reported no target framework of these projects, so their shipped dependencies are unknown: $($unevaluated -join ', ')." }

        $shippedDependencies = @{}
        foreach ($packageAtRevision in $projectOfEachPackageAtRevision.Keys) { $shippedDependencies[$packageAtRevision] = $dependenciesOfEachProject[$projectOfEachPackageAtRevision[$packageAtRevision]] }
        return $shippedDependencies
    } finally {
        Remove-Item -LiteralPath $temporaryFolder -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function ExtractMSBuildFilesAt([string]$Revision, [string]$Folder) {
    # Extracts the files that MSBuild's evaluation of a package's project reads at the revision into the folder, at their
    # paths from the repository root, and returns the folder: each .props and .targets file, and the project files under src.
    # The folder is the work tree of a restore that writes no index. Git alone does it: an archive would need tar, and Git
    # for Windows' tar, first on some PATHs, takes the drive letter of an archive's path for a host.
    New-Item -ItemType Directory -Path $Folder | Out-Null
    git -C $RepositoryRoot "--work-tree=$Folder" restore "--source=$Revision" --worktree -- ':(glob)**/*.props' ':(glob)**/*.targets' ':(glob)src/*/*.csproj'
    if ($LASTEXITCODE -ne 0) { throw "Can't check out the MSBuild files at $Revision into $Folder." }
    return $Folder
}

function EvaluateShippedDependencies([string[]]$Projects, [string]$TemporaryFolder) {
    # The shipped dependencies of each project, as the CompzeShippedDependency items that $ShippedDependenciesTargets
    # returns, from one MSBuild run, with the SDK the repository's global.json selects.
    [System.IO.File]::WriteAllText((Join-Path $TemporaryFolder 'ShippedDependencies.targets'), $ShippedDependenciesTargets)
    $projectItems = ($Projects | ForEach-Object { "    <CompzeEvaluatedProject Include=`"$([System.Security.SecurityElement]::Escape($_))`" />" }) -join "`n"
    $probe = Join-Path $TemporaryFolder 'ShippedDependencies.proj'
    [System.IO.File]::WriteAllText($probe, $ShippedDependenciesProbe.Replace('<!-- the projects -->', $projectItems))
    Copy-Item -LiteralPath (Join-Path $RepositoryRoot 'global.json') -Destination $TemporaryFolder

    $result = Join-Path $TemporaryFolder 'result.json'
    Push-Location -LiteralPath $TemporaryFolder
    try {
        $output = @(dotnet msbuild $probe -nologo -nodeReuse:false -target:CompzeShippedDependenciesOfEachProject `
                -getTargetResult:CompzeShippedDependenciesOfEachProject "-getResultOutputFile:$result" 2>&1)
        $exitCode = $LASTEXITCODE
    } finally {
        Pop-Location
    }
    if ($exitCode -ne 0 -or -not (Test-Path -LiteralPath $result)) {
        throw "MSBuild couldn't evaluate the packages' shipped dependencies (exit code $exitCode):`n$($output -join "`n")"
    }
    $targetResult = (Get-Content -LiteralPath $result -Raw | ConvertFrom-Json).TargetResults.CompzeShippedDependenciesOfEachProject
    if ($targetResult.Result -ne 'Success') { throw "MSBuild couldn't evaluate the packages' shipped dependencies:`n$($output -join "`n")" }
    return @($targetResult.Items)
}

function ConvertFromShippedDependencyItem($Item) {
    # A CompzeShippedDependency item as a dependency: its TargetFramework, Kind, the Dependency, the Requirement the package
    # has of it, and its Key, the same for a package whether a PackageReference or a ProjectReference gives it. A package
    # reference's requirement is its version, and the assets it includes, excludes or keeps private when it names them: they
    # decide what the nuspec says of the dependency. A project reference's is the version its project file states. Of a
    # target framework or a shared framework, only whether the package has it counts.
    $dependency = if ($Item.Kind -eq 'ProjectReference') { [System.IO.Path]::GetFileNameWithoutExtension($Item.Identity) } else { $Item.Identity }
    $key = switch ($Item.Kind) {
        'TargetFramework' { $Item.TargetFramework }
        'FrameworkReference' { "$($Item.TargetFramework) shared framework $dependency" }
        default { "$($Item.TargetFramework) package $dependency" }
    }
    $requirement = switch ($Item.Kind) {
        'TargetFramework' { 'targeted' }
        'FrameworkReference' { 'referenced' }
        'ProjectReference' { VersionStatedIn ([System.IO.File]::ReadAllText($Item.Identity)) "$($Item.Identity), which $($Item.MSBuildSourceProjectFile) references as a project" }
        'PackageReference' {
            $metadata = @(foreach ($name in 'Version', 'IncludeAssets', 'ExcludeAssets', 'PrivateAssets') {
                $value = $Item.PSObject.Properties[$name]
                if ($value -and $value.Value) { if ($name -eq 'Version') { $value.Value } else { "$name $($value.Value)" } }
            })
            $metadata -join ', '
        }
        default { throw "The shipped dependencies MSBuild returned hold an item of a kind ShippedDependencies.ps1 doesn't know: $($Item.Kind)." }
    }
    return [PSCustomObject]@{ Key = $key; TargetFramework = $Item.TargetFramework; Kind = $Item.Kind; Dependency = $dependency; Requirement = $requirement }
}

# Imported into each project evaluated, through CustomAfterMicrosoftCommonTargets. A project with several target frameworks
# is evaluated once for each.
$ShippedDependenciesTargets = @'
<Project>
  <Target Name="CompzeShippedDependencies" Returns="@(CompzeShippedDependency)">
    <ItemGroup Condition="'$(TargetFramework)' == ''">
      <_CompzeTargetFramework Include="$(TargetFrameworks)" />
    </ItemGroup>
    <MSBuild Condition="'$(TargetFramework)' == ''" Projects="$(MSBuildProjectFullPath)" Targets="CompzeShippedDependencies" Properties="TargetFramework=%(_CompzeTargetFramework.Identity)">
      <Output TaskParameter="TargetOutputs" ItemName="CompzeShippedDependency" />
    </MSBuild>
    <ItemGroup Condition="'$(TargetFramework)' != ''">
      <CompzeShippedDependency Include="$(TargetFramework)" Kind="TargetFramework" TargetFramework="$(TargetFramework)" />
      <CompzeShippedDependency Include="@(PackageReference)" Condition="'%(PackageReference.IsImplicitlyDefined)' != 'true' And '%(PackageReference.PrivateAssets)' != 'all'" Kind="PackageReference" TargetFramework="$(TargetFramework)" />
      <CompzeShippedDependency Include="@(FrameworkReference)" Condition="'%(FrameworkReference.IsImplicitlyDefined)' != 'true'" Kind="FrameworkReference" TargetFramework="$(TargetFramework)" />
      <!-- By its project file's full path: a project under src is the package of its file name, src/<PackageId>/<PackageId>.csproj.
           Not one whose PrivateAssets are all, which pack leaves out of the nuspec too, such as the analyzers' project that
           Compze.Teventive packs, and that Directory.Build.targets gives every project as its analyzer. -->
      <CompzeShippedDependency Include="@(ProjectReference->'%(FullPath)')" Condition="'%(ProjectReference.PrivateAssets)' != 'all'" Kind="ProjectReference" TargetFramework="$(TargetFramework)" />
    </ItemGroup>
  </Target>
</Project>
'@

# The project MSBuild runs: it asks each project evaluated for its shipped dependencies.
$ShippedDependenciesProbe = @'
<Project>
  <ItemGroup>
<!-- the projects -->
  </ItemGroup>
  <Target Name="CompzeShippedDependenciesOfEachProject" Returns="@(CompzeShippedDependency)">
    <MSBuild Projects="@(CompzeEvaluatedProject)" Targets="CompzeShippedDependencies"
             Properties="CustomAfterMicrosoftCommonTargets=$(MSBuildThisFileDirectory)ShippedDependencies.targets">
      <Output TaskParameter="TargetOutputs" ItemName="CompzeShippedDependency" />
    </MSBuild>
  </Target>
</Project>
'@
