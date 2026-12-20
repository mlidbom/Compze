# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Get-PublicApiComparison {
    <#
    .SYNOPSIS
    The public API changes between two sides, project by project, as objects: what C-Compare-PublicApi reports

    .DESCRIPTION
    C-Compare-PublicApi's help says how the sides are compared, and what each change means. This function compares them,
    and returns what changed; C-Compare-PublicApi writes it as Markdown.

    .PARAMETER Base
    What to compare against: its merge-base with Head, as git diff Base...Head does.

    .PARAMETER SinceRelease
    Compares each project with its last release before Head instead of with Base (Find-PreviousReleaseTag).

    .PARAMETER Head
    The commit to compare. The working tree, uncommitted changes included, when not given.

    .PARAMETER Projects
    The projects to compare, by name, wildcards allowed. Defaults to the Compze projects under src with changed files: since
    the merge-base, or, with SinceRelease, the packages changed since their last release, and those never released.

    .PARAMETER MaxCpuCount
    How many MSBuild nodes each revision's build uses, as in C-Build.

    .OUTPUTS
    One object:
    - Description: what was compared with what, as a sentence.
    - Releases: with SinceRelease, each project's last release tag, $null for one never released, by project.
    - Projects: one object for each project that changed: Project; AddedTypes, each a Type and its Members; RemovedTypes;
      Moves, the types moved or renamed into it, each with its Base and Head type, the Evidence that pairs them, and its
      Changes; ChangedTypes, each a Type, on the head side, and its Changes; ProjectsMovedTo, the projects that its types
      moved to; and Counts, of AddedMembers, RemovedMembers, ChangedMembers and ChangedTypes in the types on both sides.
      Changes are a type's: its Declaration, $null when it didn't change, or its Before and Now; and its Members, each a
      Change, removed, changed or added, with its Before and Now.
    - Unchanged: the projects compared whose public API didn't change.
    Each type and member is an object of DocFX's: Uid, Kind, Parent, FullName, Assembly, Namespace, SourcePath, Declaration,
    and IsExtensionBlockMember. The built assembly supplies implicit constructors and members of C# 14
    extension blocks, which DocFX skips. None when no project is to be compared: then Projects and Unchanged are empty.
    #>
    [CmdletBinding(DefaultParameterSetName = 'AgainstBase')]
    param(
        [Parameter(ParameterSetName = 'AgainstBase')]
        [string]$Base = "main",
        [Parameter(ParameterSetName = 'SinceRelease', Mandatory = $true)]
        [switch]$SinceRelease,
        [string]$Head,
        [string[]]$Projects,
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )

    $ErrorActionPreference = 'Stop'
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")

    # The helpers come first: PowerShell knows a function only once its definition has run.

    function Invoke-Git {
        $output = & git -C $script:CompzeRoot @args
        if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed with exit code $LASTEXITCODE" }
        $output
    }

    # Without rename detection, a renamed file is listed under both its paths, so that a renamed project is compared under
    # its old name as well as its new one.
    function Get-ChangedPaths([string]$since, [string[]]$pathspecs) {
        if ($Head) { Invoke-Git diff --name-only --no-renames $since $Head '--' @pathspecs }
        else { @(Invoke-Git diff --name-only --no-renames $since '--' @pathspecs) + @(Invoke-Git ls-files --others --exclude-standard '--' @pathspecs) }
    }

    function Get-ChangedProjects([string]$mergeBase) {
        Get-ChangedPaths $mergeBase 'src' | ForEach-Object { ($_ -split '/')[1] } | Where-Object { $_ -like 'Compze.*' } | Sort-Object -Unique
    }

    # The files under src that git sees renamed, at its default of 50% similar. In the working tree, it sees only files that
    # git tracks.
    function Get-FileRenames([string]$since) {
        $statuses = if ($Head) { Invoke-Git diff -M --name-status $since $Head '--' src } else { Invoke-Git diff -M --name-status $since '--' src }
        foreach ($status in $statuses) {
            if ($status -match '^R(\d+)\t(.+)\t(.+)$') { [pscustomobject]@{ Old = $Matches[2]; New = $Matches[3]; Similarity = [int]$Matches[1] } }
        }
    }

    # The projects whose project file git sees renamed, src/<Old>/<Old>.csproj to src/<New>/<New>.csproj.
    function Get-ProjectRenames([object[]]$fileRenames) {
        foreach ($rename in $fileRenames) {
            if ($rename.Old -match '^src/([^/]+)/\1\.csproj$') {
                $old = $Matches[1]
                if ($rename.New -match '^src/([^/]+)/\1\.csproj$') { [pscustomobject]@{ Old = $old; New = $Matches[1] } }
            }
        }
    }

    # A file of a commit, or of the working tree when the commit is empty.
    function Get-RevisionSource([string]$commit, [string]$path) {
        if (-not $commit) {
            $file = Join-Path $script:CompzeRoot $path
            if (Test-Path -LiteralPath $file) { return Get-Content -Raw -LiteralPath $file }
            return ''
        }
        & git -C $script:CompzeRoot cat-file -e "$($commit):$path" 2>$null
        if ($LASTEXITCODE -ne 0) { return '' }
        (Invoke-Git show "$($commit):$path") -join "`n"
    }

    # A file of the head side: of the commit Head, or of the working tree.
    function Get-HeadSource([string]$path) { Get-RevisionSource $Head $path }

    function Get-HeadProjects {
        if ($Head) { @(Invoke-Git ls-tree --name-only $Head src/) | ForEach-Object { ($_ -split '/')[1] } }
        else { @(Get-ChildItem (Join-Path $script:CompzeSrcRoot '*') -Directory | ForEach-Object Name) }
    }

    # Whether the project is a package that releases publish (.github/scripts/lib/CompzeVersion.ps1).
    function Test-PublishedPackage([string]$project) {
        $projectFile = Get-HeadSource "src/$project/$project.csproj"
        $projectFile -and (GetPublishedVersionOfProject $projectFile (ReadCompzeVersion (Get-HeadSource $script:CompzeVersionFile)))
    }

    function Select-MatchingProjects([string[]]$names) {
        $names | Sort-Object -Unique | Where-Object { $name = $_; $Projects | Where-Object { $name -like $_ } }
    }

    function Get-MergeBaseComparisonProjects([string]$mergeBase) {
        if (-not $Projects) { return @(Get-ChangedProjects $mergeBase) }
        $baseProjects = @(Invoke-Git ls-tree --name-only $mergeBase src/) | ForEach-Object { ($_ -split '/')[1] }
        Select-MatchingProjects (@($baseProjects) + @(Get-HeadProjects))
    }

    # The packages changed since their last release, or never released; or those Projects names. Each one's last release
    # tag goes into releaseTags, $null for one never released.
    function Get-ReleaseComparisonProjects([string]$headCommit, $releaseTags) {
        $candidates = if ($Projects) { @(Select-MatchingProjects @(Get-HeadProjects)) } else { @(Get-HeadProjects | Where-Object { $_ -like 'Compze.*' -and (Test-PublishedPackage $_) }) }
        foreach ($project in $candidates) {
            $releaseTag = Find-ProjectReleaseTag $project $headCommit
            if ($Projects -or -not $releaseTag -or @(Get-ChangedPaths $releaseTag @("src/$project")).Count -gt 0) {
                $releaseTags[$project] = $releaseTag
                $project
            }
        }
    }

    function Find-ProjectReleaseTag([string]$project, [string]$headCommit) {
        Find-PreviousReleaseTag -PackageId $project -Commit $headCommit -IncludeCommitTags:(-not $Head)
    }

    function New-ComparisonWorktree([string]$commit, [string]$folder) {
        Invoke-Git worktree add --detach --quiet $folder $commit | Out-Null
        $folder
    }

    function Remove-ComparisonWorktree([string]$folder) {
        if (Test-Path $folder) { & git -C $script:CompzeRoot worktree remove --force $folder 2>$null | Out-Null }
    }

    # A declaration per public and protected type and member of the side's projects, keyed by DocFX's uid. A project that doesn't
    # exist on the side, such as one the branch adds, has none.
    function Get-RevisionPublicApi([string]$root, [string[]]$projectNames, [string]$workFolder) {
        $existing = @($projectNames | Where-Object { Test-Path (Join-Path $root "src/$_/$_.csproj") })
        if ($existing.Count -eq 0) { return @{} }

        Build-SelectedProjects $root $existing $workFolder

        $api = Read-DocfxMetadataFolder (New-DocfxMetadata $root $existing $workFolder)
        foreach ($item in $api.Values) {
            if ($item.SourcePath) { $item.SourcePath = [System.IO.Path]::GetRelativePath($root, $item.SourcePath) -replace '\\', '/' }
        }
        Add-AssemblyMembers $api @($existing | ForEach-Object { Get-BuiltAssemblyPath $root $_ })
        $api
    }

    # Give restore and build the same entry points. A solution of just these csprojs would make FlexRef
    # take the dependencies outside the selection from packages, losing the revision's own code.
    function Build-SelectedProjects([string]$root, [string[]]$projects, [string]$folder) {
        $build = [xml]@'
<Project DefaultTargets="Build">
  <Import Project="$(MSBuildToolsPath)/NuGet.targets" />
  <ItemGroup />
  <Target Name="Build">
    <MSBuild Projects="@(RestoreGraphProjectInputItems)" Targets="Build" BuildInParallel="true" />
  </Target>
</Project>
'@
        $entries = $build.SelectSingleNode('/Project/ItemGroup')
        foreach ($project in $projects) {
            $entry = $build.CreateElement('RestoreGraphProjectInputItems')
            $entry.SetAttribute('Include', (Join-Path $root "src/$project/$project.csproj"))
            $null = $entries.AppendChild($entry)
        }
        New-Item -ItemType Directory -Force $folder | Out-Null
        $path = Join-Path $folder 'PublicApi.proj'
        $build.Save($path)
        $output = & dotnet build (Get-ArgumentsThatKeepABuildToItsShareOfTheMachine -MaxCpuCount $MaxCpuCount) -c Debug -nologo -v q $path 2>&1
        if ($LASTEXITCODE -ne 0) { throw "Building the public API in $root failed:`n$($output -join "`n")" }
    }

    # The assembly the build of the project wrote last: a checkout's working tree may hold builds for other target frameworks.
    function Get-BuiltAssemblyPath([string]$root, [string]$project) {
        $assembly = Get-ChildItem -Path (Join-Path $root "src/$project/bin/Debug") -Filter "$project.dll" -Recurse -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
        if (-not $assembly) { throw "Building $project in $root wrote no $project.dll under src/$project/bin/Debug." }
        $assembly.FullName
    }

    # The folder of DocFX's public API declarations for the selected csprojs.
    function New-DocfxMetadata([string]$root, [string[]]$projects, [string]$folder) {
        $docfxJson = @{
            metadata = @(@{
                src                   = @(@{ src = (Join-Path $root 'src'); files = @($projects | ForEach-Object { "$_/$_.csproj" }) })
                dest                  = 'api'
                outputFormat          = 'mref'
                includePrivateMembers = $false
            })
        }
        $docfxJsonPath = Join-Path $folder 'docfx.json'
        $docfxJson | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 $docfxJsonPath
        $output = Invoke-Docfx metadata $docfxJsonPath
        if ($LASTEXITCODE -ne 0) { throw "docfx metadata failed for $root`:`n$($output -join "`n")" }
        Join-Path $folder 'api'
    }

    # DocFX, at the version the repository's tool manifest, .config/dotnet-tools.json, names: dotnet finds the manifest from
    # the folder it runs in.
    function Invoke-Docfx {
        Push-Location $script:CompzeRoot
        try { & dotnet tool run docfx @args 2>&1 }
        finally { Pop-Location }
    }

    function Read-DocfxMetadataFolder([string]$folder) {
        $items = @{}
        #todo: A base with no declarations throws here because DocFX writes no api folder. Distinguish an empty API from a failed extraction.
        Get-ChildItem $folder -Filter '*.yml' | Where-Object Name -ne 'toc.yml' |
            ForEach-Object { foreach ($item in (Read-DocfxMetadataFile $_.FullName)) { $items[$item.Uid] = $item } }
        $items
    }

    function New-ApiItem([string]$uid) {
        [pscustomobject]@{ Uid = $uid; Kind = ''; Parent = ''; FullName = ''; Assembly = ''; Namespace = ''; SourcePath = ''; Declaration = ''; IsExtensionBlockMember = $false }
    }

    # DocFX lists declared constructors. Retain those declarations and add a missing parameterless constructor
    # only when the class is in the public API and its assembly exposes that constructor.
    # DocFX skips C# 14 extension blocks altogether, sometimes including their declaring static class.
    function Add-AssemblyMembers([hashtable]$api, [string[]]$assemblies) {
        $lines = & dotnet run --file (Join-Path $PSScriptRoot 'PublicApiFromAssemblies.cs') -- @assemblies 2>&1
        if ($LASTEXITCODE -ne 0) { throw "Reading the public API of $($assemblies -join ', ') failed:`n$($lines -join "`n")" }
        foreach ($line in $lines) {
            $assembly, $classUid, $key, $kind, $declaration = "$line" -split "`t", 5
            $uid = "$classUid.$key"
            $isExtension = $kind -ne 'Constructor'
            if (-not $isExtension) {
                $class = $api[$classUid]
                if (!$class -or $class.Kind -ne 'Class' -or $class.Assembly -ne $assembly -or $api.ContainsKey($uid)) { continue }
            } elseif (-not $api.ContainsKey($classUid)) {
                $class = New-ApiItem $classUid
                $class.Kind = 'Class'; $class.FullName = $classUid; $class.Assembly = $assembly; $class.Namespace = $classUid -replace '\.[^.]+$', ''
                $class.Declaration = "public static class $(($classUid -split '\.')[-1])"
                $api[$classUid] = $class
            }
            $member = New-ApiItem $uid
            $member.Kind = $kind; $member.Parent = $classUid; $member.Assembly = $assembly; $member.Namespace = $api[$classUid].Namespace
            $member.Declaration = $declaration; $member.IsExtensionBlockMember = $isExtension
            $api[$member.Uid] = $member
        }
    }

    # The types and members a DocFX metadata file describes. It reads the few fields it needs line by line, so
    # the command needs no YAML module.
    function Read-DocfxMetadataFile([string]$ymlFile) {
        $lines = Get-Content -LiteralPath $ymlFile

        # A line of a declaration that goes on over several lines: indented under it, or blank between such lines, as
        # between an attribute and what it's on.
        function Test-YamlContinuation([int]$lineIndex) {
            if ($lineIndex -ge $lines.Count) { return $false }
            if ($lines[$lineIndex] -match '^      ') { return $true }
            $lines[$lineIndex] -eq '' -and $lineIndex + 1 -lt $lines.Count -and $lines[$lineIndex + 1] -match '^      '
        }

        $items = [System.Collections.Generic.List[object]]::new()
        $item = $null
        $inAssemblies = $false
        $inSource = $false
        for ($index = 0; $index -lt $lines.Count; $index++) {
            $line = $lines[$index]
            if ($line -eq 'references:') { break }
            if ($line -match '^- uid: (.+)$') {
                $item = New-ApiItem (Remove-YamlQuotes $Matches[1])
                $items.Add($item)
                $inAssemblies = $false
                $inSource = $false
                continue
            }
            if (-not $item) { continue }
            if ($inAssemblies -and $line -match '^  - (.+)$') { if (-not $item.Assembly) { $item.Assembly = $Matches[1] }; continue }
            $inAssemblies = $line -eq '  assemblies:'
            if ($line -match '^  \S') { $inSource = $line -eq '  source:' }
            elseif ($inSource -and $line -match '^    path: (.+)$') { $item.SourcePath = Remove-YamlQuotes $Matches[1]; continue }
            if ($line -match '^  type: (.+)$') { $item.Kind = $Matches[1] }
            elseif ($line -match '^  parent: (.+)$') { $item.Parent = Remove-YamlQuotes $Matches[1] }
            elseif ($line -match '^  fullName: (.+)$') { $item.FullName = Remove-YamlQuotes $Matches[1] }
            elseif ($line -match '^  namespace: (.+)$') { $item.Namespace = Remove-YamlQuotes $Matches[1] }
            elseif ($line -match '^    content: (.*)$' -and $lines[$index - 1] -eq '  syntax:') {
                $value = $Matches[1]
                $continuation = [System.Collections.Generic.List[string]]::new()
                while (Test-YamlContinuation ($index + 1)) {
                    $index++
                    if ($lines[$index]) { $continuation.Add($lines[$index].Trim()) }
                }
                if ($value -match '^[|>][-+]?$') { $value = $continuation -join ' ' }
                elseif ($continuation.Count -gt 0) { $value = (@($value) + $continuation) -join ' ' }
                $item.Declaration = (Remove-YamlQuotes $value) -replace '\s+', ' '
            }
        }
        $items | Where-Object { $_.Kind -ne 'Namespace' }
    }

    function Remove-YamlQuotes([string]$value) {
        if ($value -match "^'(.*)'$") { return $Matches[1] -replace "''", "'" }
        if ($value -match '^"(.*)"$') { return $Matches[1] -replace '\\"', '"' -replace '\\n', ' ' -replace '\\\\', '\' }
        $value
    }

    function Test-ApiType($item) { $item.Kind -in 'Class', 'Struct', 'Interface', 'Enum', 'Delegate' }

    function Get-ApiTypes([hashtable]$api) {
        $types = @{}
        foreach ($item in $api.Values) { if (Test-ApiType $item) { $types[$item.Uid] = $item } }
        $types
    }

    # The members of each type, by the type's uid.
    function Group-ApiMembersByType([hashtable]$api) {
        $members = @{}
        foreach ($item in $api.Values) {
            if (Test-ApiType $item) { continue }
            if (-not $members.ContainsKey($item.Parent)) { $members[$item.Parent] = [System.Collections.Generic.List[object]]::new() }
            $members[$item.Parent].Add($item)
        }
        $members
    }

    # The members of the type of the uid, none for a type with none.
    function Get-TypeMembers([hashtable]$membersByType, [string]$typeUid) { if ($membersByType.ContainsKey($typeUid)) { $membersByType[$typeUid] } }

    # A type's name in its namespace, as in its uid: with the outer types of a nested type, and the arity of a generic one,
    # such as TeventStoreApi.TommandApi.AddTaggregate`1.
    function Get-NamespaceRelativeTypeName($type) {
        if ($type.Namespace -and $type.Uid.StartsWith("$($type.Namespace).", [System.StringComparison]::Ordinal)) { return $type.Uid.Substring($type.Namespace.Length + 1) }
        $type.Uid
    }

    # A type's own name, without its namespace and outer types, as in its uid: AddTaggregate`1.
    function Get-TypeNameWithArity($type) { ((Get-NamespaceRelativeTypeName $type) -split '\.')[-1] }

    # A type's own name as C# writes it in a declaration, without the arity: AddTaggregate.
    function Get-SimpleTypeName($type) { (Get-TypeNameWithArity $type) -replace '`\d+$', '' }

    function New-TypePair($baseType, $headType, [string]$evidence) { [pscustomobject]@{ Base = $baseType; Head = $headType; Evidence = $evidence } }

    # Each removed type paired with the added type that is the same type, moved to another namespace or project, or
    # renamed, as far as the evidence C-Compare-PublicApi's help lists shows it.
    function Find-TypePairs([hashtable]$baseTypes, [hashtable]$headTypes, [object[]]$fileRenames) {
        $pairs = [System.Collections.Generic.List[object]]::new()
        foreach ($uid in @($baseTypes.Keys | Where-Object { $headTypes.ContainsKey($_) -and $baseTypes[$_].Assembly -ne $headTypes[$_].Assembly } | Sort-Object)) {
            $pairs.Add((New-TypePair $baseTypes[$uid] $headTypes[$uid] 'the same full name'))
        }
        $removed = @{}; foreach ($type in $baseTypes.Values) { if (-not $headTypes.ContainsKey($type.Uid)) { $removed[$type.Uid] = $type } }
        $added = @{}; foreach ($type in $headTypes.Values) { if (-not $baseTypes.ContainsKey($type.Uid)) { $added[$type.Uid] = $type } }
        $projectRenames = @(Get-ProjectRenames $fileRenames)

        function Add-UnambiguousTypePairs([object[]]$proposals) {
            foreach ($pair in (Select-UnambiguousTypePairs $proposals)) {
                $pairs.Add($pair)
                $removed.Remove($pair.Base.Uid)
                $added.Remove($pair.Head.Uid)
            }
        }

        do {
            $pairedBefore = $pairs.Count
            Add-UnambiguousTypePairs @(Get-FileBasedTypePairProposals $removed $added $fileRenames $pairs)
            Add-UnambiguousTypePairs @(Get-NamespaceBasedTypePairProposals $removed $added $projectRenames $pairs)
        } while ($pairs.Count -gt $pairedBefore)
        $pairs
    }

    # The proposed pairs in which neither type is proposed with another: the first evidence given for each.
    function Select-UnambiguousTypePairs([object[]]$proposals) {
        $distinct = @($proposals | Group-Object { "$($_.Base.Uid)|$($_.Head.Uid)" } | ForEach-Object { $_.Group[0] })
        $proposalsOfBase = @{}; $proposalsOfHead = @{}
        foreach ($proposal in $distinct) { $proposalsOfBase[$proposal.Base.Uid] += 1; $proposalsOfHead[$proposal.Head.Uid] += 1 }
        $distinct | Where-Object { $proposalsOfBase[$_.Base.Uid] -eq 1 -and $proposalsOfHead[$_.Head.Uid] -eq 1 }
    }

    # Pairs proposed by the files that declare the types: a file git sees renamed, a file with the same path on both sides,
    # or the files of two types already paired. In them, the types of the same name pair, and then the one type left
    # unpaired on each side, if there is one.
    function Get-FileBasedTypePairProposals([hashtable]$removed, [hashtable]$added, [object[]]$fileRenames, $pairs) {
        $filePairs = [ordered]@{}
        function Add-FilePair([string]$old, [string]$new, [string]$description) {
            if ($old -and $new -and -not $filePairs.Contains("$old|$new")) { $filePairs["$old|$new"] = [pscustomobject]@{ Old = $old; New = $new; Description = $description } }
        }
        foreach ($rename in $fileRenames) { Add-FilePair $rename.Old $rename.New "``$($rename.Old)``, and in ``$($rename.New)``, which git sees as its rename ($($rename.Similarity)% similar)" }
        foreach ($pair in $pairs) { Add-FilePair $pair.Base.SourcePath $pair.Head.SourcePath "``$($pair.Base.SourcePath)``, and in ``$($pair.Head.SourcePath)``, the files of ``$(Get-NamespaceRelativeTypeName $pair.Base)`` and ``$(Get-NamespaceRelativeTypeName $pair.Head)``, which are paired" }
        foreach ($type in $removed.Values) { Add-FilePair $type.SourcePath $type.SourcePath "``$($type.SourcePath)``, on both sides" }

        foreach ($filePair in $filePairs.Values) {
            $before = @($removed.Values | Where-Object SourcePath -eq $filePair.Old)
            $after = @($added.Values | Where-Object SourcePath -eq $filePair.New)
            if ($before.Count -eq 0 -or $after.Count -eq 0) { continue }
            $byName = @(foreach ($type in $before) {
                $sameName = @($after | Where-Object { (Get-TypeNameWithArity $_) -ceq (Get-TypeNameWithArity $type) })
                if ($sameName.Count -eq 1) { New-TypePair $type $sameName[0] "its file: the type of the same name in $($filePair.Description)" }
            })
            $byName
            $beforeLeft = @($before | Where-Object { $_.Uid -notin $byName.Base.Uid })
            $afterLeft = @($after | Where-Object { $_.Uid -notin $byName.Head.Uid })
            if ($beforeLeft.Count -eq 1 -and $afterLeft.Count -eq 1) { New-TypePair $beforeLeft[0] $afterLeft[0] "its file: the one type left unpaired in $($filePair.Description)" }
        }
    }

    # Pairs proposed by the moves of namespaces: a project's rename moves the namespaces under the project's name, and a
    # type already paired moves its own. A removed type pairs with the added type in the namespace it moved to that has its
    # name, or its name renamed as the namespace was.
    function Get-NamespaceBasedTypePairProposals([hashtable]$removed, [hashtable]$added, [object[]]$projectRenames, $pairs) {
        $moves = [ordered]@{}
        function Add-NamespaceMove([string]$old, [string]$new, [string]$description) {
            if ($old -and $new -and $old -cne $new -and -not $moves.Contains("$old|$new")) { $moves["$old|$new"] = [pscustomobject]@{ Old = $old; New = $new; Description = $description } }
        }
        foreach ($rename in $projectRenames) { Add-NamespaceMove $rename.Old $rename.New "the rename of the project $($rename.Old) to $($rename.New)" }
        foreach ($pair in $pairs) { Add-NamespaceMove $pair.Base.Namespace $pair.Head.Namespace "the move of ``$($pair.Base.FullName)`` to ``$($pair.Head.FullName)``" }

        foreach ($type in $removed.Values) {
            foreach ($move in ($moves.Values | Sort-Object { $_.Old.Length } -Descending)) {
                if ($type.Namespace -cne $move.Old -and -not $type.Namespace.StartsWith("$($move.Old).", [System.StringComparison]::Ordinal)) { continue }
                $namespace = $move.New + $type.Namespace.Substring($move.Old.Length)
                $name = Get-NamespaceRelativeTypeName $type
                $evidence = "its namespace's move from ``$($type.Namespace)`` to ``$namespace``, shown by $($move.Description)"
                if ($added.ContainsKey("$namespace.$name")) { New-TypePair $type $added["$namespace.$name"] $evidence }
                $segment = Find-RenamedNamespaceSegment $move
                if (-not $segment) { continue }
                $renamedName = $name -creplace "$([regex]::Escape($segment.Old))(?![a-z])", $segment.New
                if ($renamedName -cne $name -and $added.ContainsKey("$namespace.$renamedName")) {
                    New-TypePair $type $added["$namespace.$renamedName"] "$evidence, with $($segment.Old) renamed $($segment.New) in its name too"
                }
            }
        }
    }

    # The one segment of a namespace that a move renames, such as StateStore to MemoryImageStateStore. None when the move
    # changes more than one segment, or the number of them.
    function Find-RenamedNamespaceSegment($move) {
        $old = @($move.Old -split '\.'); $new = @($move.New -split '\.')
        if ($old.Count -ne $new.Count) { return $null }
        $differing = @(0..($old.Count - 1) | Where-Object { $old[$_] -cne $new[$_] })
        if ($differing.Count -ne 1) { return $null }
        [pscustomobject]@{ Old = $old[$differing[0]]; New = $new[$differing[0]] }
    }

    # What the paired types are called on the head side, for reading the base side with: in uids, a paired type's full name
    # before is replaced by its full name now, and in declarations, its simple name before by its simple name now. A generic
    # type's uid is used without its arity, as a member's uid names it in a parameter:
    # Compze.Teventive.ITeventRoutedPart{System.String}.
    function Get-HeadTypeNameMap([object[]]$pairs) {
        $uids = @{}; $simpleNames = @{}
        foreach ($pair in $pairs) {
            $uidBefore = $pair.Base.Uid -replace '`\d+$', ''; $uidNow = $pair.Head.Uid -replace '`\d+$', ''
            if ($uidBefore -cne $uidNow) { $uids[$uidBefore] = $uidNow }
            $simpleNameBefore = Get-SimpleTypeName $pair.Base; $simpleNameNow = Get-SimpleTypeName $pair.Head
            if ($simpleNameBefore -cne $simpleNameNow) { $simpleNames[$simpleNameBefore] = $simpleNameNow }
        }
        [pscustomobject]@{
            Uids              = $uids
            UidPattern        = Get-NameAlternationPattern $uids.Keys '(?<![\w.`])' '(?!\w)'
            SimpleNames       = $simpleNames
            SimpleNamePattern = Get-NameAlternationPattern $simpleNames.Keys '\b' '\b'
        }
    }

    # A regular expression that matches any of the names, the longest first.
    function Get-NameAlternationPattern([string[]]$names, [string]$before, [string]$after) {
        if (-not $names) { return '' }
        "$before(?:$(($names | Sort-Object Length -Descending | ForEach-Object { [regex]::Escape($_) }) -join '|'))$after"
    }

    function ConvertTo-HeadTypeNames([string]$text, [string]$pattern, [hashtable]$names) {
        if (-not $pattern) { return $text }
        $text -creplace $pattern, { $names[$_.Value] }
    }

    # A type's declaration with the types it derives from and implements, after its ' : ', in ordinal order. They are a set:
    # DocFX lists them in an order that follows the internal interfaces the type implements too, so a type that implements
    # one more internal interface can list the same public ones in another order, which changes nothing a consumer compiles
    # against. A generic type's constraints, from its ' where ', retain their position.
    function Sort-DeclarationBaseTypes([string]$declaration) {
        $depth = 0
        $baseTypesStart = -1
        $baseTypesEnd = $declaration.Length
        for ($index = 0; $index -lt $declaration.Length; $index++) {
            $character = $declaration[$index]
            if ($character -in '<', '(', '[') { $depth++ }
            elseif ($character -in '>', ')', ']') { $depth-- }
            elseif ($depth -eq 0 -and $character -eq ' ') {
                $rest = $declaration.Substring($index)
                if ($rest.StartsWith(' where ', [System.StringComparison]::Ordinal)) {
                    if ($baseTypesStart -lt 0) { return $declaration }
                    $baseTypesEnd = $index
                    break
                }
                if ($baseTypesStart -lt 0 -and $rest.StartsWith(' : ', [System.StringComparison]::Ordinal)) { $baseTypesStart = $index + 3 }
            }
        }
        if ($baseTypesStart -lt 0) { return $declaration }

        [string[]]$baseTypes = @(Split-TopLevelTypeList $declaration.Substring($baseTypesStart, $baseTypesEnd - $baseTypesStart))
        [Array]::Sort($baseTypes, [System.StringComparer]::Ordinal)
        $declaration.Substring(0, $baseTypesStart) + ($baseTypes -join ', ') + $declaration.Substring($baseTypesEnd)
    }

    # The parts of a list of types separated by its commas that aren't within a type's type arguments, trimmed.
    function Split-TopLevelTypeList([string]$list) {
        $depth = 0
        $partStart = 0
        for ($index = 0; $index -lt $list.Length; $index++) {
            $character = $list[$index]
            if ($character -in '<', '(', '[') { $depth++ }
            elseif ($character -in '>', ')', ']') { $depth-- }
            elseif ($character -eq ',' -and $depth -eq 0) {
                $list.Substring($partStart, $index - $partStart).Trim()
                $partStart = $index + 1
            }
        }
        $list.Substring($partStart).Trim()
    }

    # A member's uid without its type's, so that a member of a paired type is found under its counterpart's.
    function Get-MemberKey($member, $type) {
        if ($member.Uid.StartsWith($type.Uid, [System.StringComparison]::Ordinal)) { return $member.Uid.Substring($type.Uid.Length) }
        $member.Uid
    }

    # A base-side member's key, read with the paired types' names on the head side: an extension block member's key names
    # types by their simple names, as its declaration does.
    function Get-HeadMemberKey($member, $type, $headSideNames) {
        $key = ConvertTo-HeadTypeNames (Get-MemberKey $member $type) $headSideNames.UidPattern $headSideNames.Uids
        if ($member.IsExtensionBlockMember) { $key = ConvertTo-HeadTypeNames $key $headSideNames.SimpleNamePattern $headSideNames.SimpleNames }
        $key
    }

    function New-MemberChange([string]$change, $before, $now) { [pscustomobject]@{ Change = $change; Before = $before; Now = $now } }

    # What changed in a type that is on both sides: its declaration, and its members added, removed and changed. The base
    # side is read with the paired types' names on the head side.
    function Get-TypeChanges($baseType, $headType, [hashtable]$baseMembers, [hashtable]$headMembers, $headSideNames) {
        # Whether the declarations differ, as read by $readAs, the base side's also with the paired types' names on the head side.
        function Test-DeclarationChange([string]$declarationBefore, [string]$declarationNow, [scriptblock]$readAs = { param($declaration) $declaration }) {
            $now = & $readAs $declarationNow
            (& $readAs $declarationBefore) -cne $now -and (& $readAs (ConvertTo-HeadTypeNames $declarationBefore $headSideNames.SimpleNamePattern $headSideNames.SimpleNames)) -cne $now
        }

        $declaration = if (Test-DeclarationChange $baseType.Declaration $headType.Declaration ${function:Sort-DeclarationBaseTypes}) { [pscustomobject]@{ Before = $baseType; Now = $headType } } else { $null }
        $members = [System.Collections.Generic.List[object]]::new()
        $before = @{}; foreach ($member in $baseMembers[$baseType.Uid]) { $before[(Get-HeadMemberKey $member $baseType $headSideNames)] = $member }
        $now = @{}; foreach ($member in $headMembers[$headType.Uid]) { $now[(Get-MemberKey $member $headType)] = $member }
        foreach ($entry in ($before.GetEnumerator() | Sort-Object { $_.Value.Declaration })) {
            if (-not $now.ContainsKey($entry.Key)) { $members.Add((New-MemberChange 'removed' $entry.Value $null)) }
            elseif (Test-DeclarationChange $entry.Value.Declaration $now[$entry.Key].Declaration) { $members.Add((New-MemberChange 'changed' $entry.Value $now[$entry.Key])) }
        }
        foreach ($entry in ($now.GetEnumerator() | Sort-Object { $_.Value.Declaration })) {
            if (-not $before.ContainsKey($entry.Key)) { $members.Add((New-MemberChange 'added' $null $entry.Value)) }
        }
        [pscustomobject]@{
            Declaration    = $declaration
            Members        = $members.ToArray()
            AddedMembers   = @($members | Where-Object Change -eq 'added').Count
            RemovedMembers = @($members | Where-Object Change -eq 'removed').Count
            ChangedMembers = @($members | Where-Object Change -eq 'changed').Count
            IsEmpty        = -not $declaration -and $members.Count -eq 0
        }
    }

    function Compare-ApiRevisions([hashtable]$baseApi, [hashtable]$headApi, [string[]]$projectNames, [object[]]$fileRenames) {
        $baseTypes = Get-ApiTypes $baseApi; $headTypes = Get-ApiTypes $headApi
        $baseMembers = Group-ApiMembersByType $baseApi; $headMembers = Group-ApiMembersByType $headApi
        $pairs = @(Find-TypePairs $baseTypes $headTypes $fileRenames)
        $paired = @{}; foreach ($pair in $pairs) { $paired["base|$($pair.Base.Uid)"] = $true; $paired["head|$($pair.Head.Uid)"] = $true }
        $headSideNames = Get-HeadTypeNameMap $pairs

        $changedProjects = [System.Collections.Generic.List[object]]::new()
        $unchanged = [System.Collections.Generic.List[string]]::new()
        foreach ($project in $projectNames) {
            $addedTypes = @($headTypes.Values | Where-Object { $_.Assembly -eq $project -and -not $baseTypes.ContainsKey($_.Uid) -and -not $paired["head|$($_.Uid)"] } | Sort-Object FullName |
                ForEach-Object { [pscustomobject]@{ Type = $_; Members = @(Get-TypeMembers $headMembers $_.Uid | Sort-Object Declaration) } })
            $removedTypes = @($baseTypes.Values | Where-Object { $_.Assembly -eq $project -and -not $headTypes.ContainsKey($_.Uid) -and -not $paired["base|$($_.Uid)"] } | Sort-Object FullName)
            $retainedTypeUids = @($headTypes.Values | Where-Object { $_.Assembly -eq $project -and $baseTypes.ContainsKey($_.Uid) -and $baseTypes[$_.Uid].Assembly -eq $project } | ForEach-Object Uid | Sort-Object)
            $projectsMovedTo = @($pairs | Where-Object { $_.Base.Assembly -eq $project -and $_.Head.Assembly -ne $project } | ForEach-Object { $_.Head.Assembly })

            $changedTypes = @(foreach ($typeUid in $retainedTypeUids) {
                $changes = Get-TypeChanges $baseTypes[$typeUid] $headTypes[$typeUid] $baseMembers $headMembers $headSideNames
                if (-not $changes.IsEmpty) { [pscustomobject]@{ Type = $headTypes[$typeUid]; Changes = $changes } }
            })
            $moves = @($pairs | Where-Object { $_.Head.Assembly -eq $project } | Sort-Object { $_.Head.FullName } | ForEach-Object {
                [pscustomobject]@{ Base = $_.Base; Head = $_.Head; Evidence = $_.Evidence; Changes = (Get-TypeChanges $_.Base $_.Head $baseMembers $headMembers $headSideNames) }
            })

            if ($addedTypes.Count + $removedTypes.Count + $changedTypes.Count + $moves.Count + $projectsMovedTo.Count -eq 0) { $unchanged.Add($project); continue }
            $counts = [pscustomobject]@{ AddedMembers = 0; RemovedMembers = 0; ChangedMembers = 0; ChangedTypes = @($changedTypes | Where-Object { $_.Changes.Declaration }).Count }
            foreach ($changes in @(@($changedTypes) + @($moves) | ForEach-Object { $_.Changes })) {
                $counts.AddedMembers += $changes.AddedMembers; $counts.RemovedMembers += $changes.RemovedMembers; $counts.ChangedMembers += $changes.ChangedMembers
            }
            $changedProjects.Add([pscustomobject]@{
                Project         = $project
                AddedTypes      = $addedTypes
                RemovedTypes    = $removedTypes
                Moves           = $moves
                ChangedTypes    = $changedTypes
                ProjectsMovedTo = $projectsMovedTo
                Counts          = $counts
            })
        }
        [pscustomobject]@{ Projects = $changedProjects.ToArray(); Unchanged = $unchanged.ToArray() }
    }

    Push-Location $script:CompzeRoot
    try { $restore = @(& dotnet tool restore 2>&1) }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw "Restoring the tools of .config/dotnet-tools.json, DocFX among them, failed:`n$($restore -join "`n")" }

    $headRef = if ($Head) { $Head } else { 'HEAD' }
    $headCommit = (Invoke-Git rev-parse "$headRef^{commit}").Trim()
    $headDescription = if ($Head) { "$Head ($((Invoke-Git rev-parse --short $Head).Trim()))" } else { "the working tree of $((Invoke-Git rev-parse --abbrev-ref HEAD).Trim())" }

    # Each side to compare the head side with: a commit, and the projects compared with it. A project never released has none.
    $releaseTags = [ordered]@{}
    if ($SinceRelease) {
        $projectNames = @(Get-ReleaseComparisonProjects $headCommit $releaseTags)
        $baseSides = @($projectNames | Where-Object { $releaseTags[$_] } | Group-Object { (Invoke-Git rev-parse "$($releaseTags[$_])^{commit}").Trim() } |
            ForEach-Object { [pscustomobject]@{ Commit = $_.Name; Projects = @($_.Group) } })
        $description = "$headDescription, against each package's last release"
    } else {
        $mergeBase = (Invoke-Git merge-base $Base $headRef).Trim()
        $projectNames = @(Get-MergeBaseComparisonProjects $mergeBase)
        $baseSides = @([pscustomobject]@{ Commit = $mergeBase; Projects = $projectNames })
        $description = "$headDescription, against its merge-base with $Base ($($mergeBase.Substring(0, 9)))"
    }
    if ($projectNames.Count -eq 0) { return [pscustomobject]@{ Description = $description; Releases = $releaseTags; Projects = @(); Unchanged = @() } }

    $workRoot = Join-Path ([System.IO.Path]::GetTempPath()) "C-Compare-PublicApi-$PID"
    $headFolder = Join-Path $workRoot 'head'
    $baseFolders = @(for ($index = 0; $index -lt $baseSides.Count; $index++) { Join-Path $workRoot "base-$index" })
    try {
        $baseApi = @{}
        $fileRenames = [System.Collections.Generic.List[object]]::new()
        for ($index = 0; $index -lt $baseSides.Count; $index++) {
            $side = $baseSides[$index]
            $sideApi = Get-RevisionPublicApi (New-ComparisonWorktree $side.Commit $baseFolders[$index]) $side.Projects (Join-Path $workRoot "base-$index-docfx")
            foreach ($entry in $sideApi.GetEnumerator()) { $baseApi[$entry.Key] = $entry.Value }
            foreach ($rename in @(Get-FileRenames $side.Commit)) { $fileRenames.Add($rename) }
        }
        $headRoot = if ($Head) { New-ComparisonWorktree $headCommit $headFolder } else { $script:CompzeRoot }
        $headApi = Get-RevisionPublicApi $headRoot $projectNames (Join-Path $workRoot 'head-docfx')

        $comparison = Compare-ApiRevisions $baseApi $headApi $projectNames $fileRenames.ToArray()
        [pscustomobject]@{ Description = $description; Releases = $releaseTags; Projects = $comparison.Projects; Unchanged = $comparison.Unchanged }
    }
    finally {
        foreach ($folder in $baseFolders) { Remove-ComparisonWorktree $folder }
        Remove-ComparisonWorktree $headFolder
        if (Test-Path $workRoot) { Remove-Item -Recurse -Force $workRoot }
        & git -C $script:CompzeRoot worktree prune
    }
}
