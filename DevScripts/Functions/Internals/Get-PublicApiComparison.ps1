# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Get-PublicApiComparison {
    <#
    .SYNOPSIS
    The public API changes between two sides, project by project, as objects: what C-Compare-PublicApi reports, and C-Find-ConsumersTheReleaseMayBreak reads

    .DESCRIPTION
    C-Compare-PublicApi's help says how the sides are compared, and what each change means. This function compares them,
    and returns what changed; C-Compare-PublicApi writes it as Markdown.

    .PARAMETER Base
    What to compare against: its merge-base with Head, as git diff Base...Head does.

    .PARAMETER SinceRelease
    Compares each project with its last release before Head instead of with Base (Get-LastReleaseTagBefore).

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
    - Projects: one object for each project that changed: Project; AddedTypes and RemovedTypes, each a Type and its Members;
      Moves, the types moved or renamed into it, each with its Base and Head type, the Evidence that pairs them, its
      Changes, and its MembersNow, every member it has on the head side; ChangedTypes, each a Type, on the head side, its
      Changes, and its MembersNow; ProjectsMovedTo, the projects that its types
      moved to; and Counts, of AddedMembers, RemovedMembers, ChangedMembers and ChangedTypes in the types on both sides.
      Changes are a type's: its Declaration, $null when it didn't change, or its Before and Now; and its Members, each a
      Change, removed, changed or added, with its Before and Now.
    - Unchanged: the projects compared whose public API didn't change.
    Each type and member is an object of DocFX's: Uid, Kind, Parent, FullName, Assembly, Namespace, SourcePath, Declaration,
    IsExtensionMember and IsExtensionBlockMember. Members of C# 14 extension blocks, which DocFX skips, are read from the built assembly
    instead. None when no project is to be compared: then Projects and Unchanged are empty.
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
    function ChangedPaths([string]$since, [string[]]$pathspecs) {
        if ($Head) { Invoke-Git diff --name-only --no-renames $since $Head '--' @pathspecs }
        else { @(Invoke-Git diff --name-only --no-renames $since '--' @pathspecs) + @(Invoke-Git ls-files --others --exclude-standard '--' @pathspecs) }
    }

    function ChangedProjects([string]$mergeBase) {
        ChangedPaths $mergeBase 'src' | ForEach-Object { ($_ -split '/')[1] } | Where-Object { $_ -like 'Compze.*' } | Sort-Object -Unique
    }

    # The files under src that git sees renamed, at its default of 50% similar. In the working tree, it sees only files that
    # git tracks.
    function FileRenames([string]$since) {
        $statuses = if ($Head) { Invoke-Git diff -M --name-status $since $Head '--' src } else { Invoke-Git diff -M --name-status $since '--' src }
        foreach ($status in $statuses) {
            if ($status -match '^R(\d+)\t(.+)\t(.+)$') { [pscustomobject]@{ Old = $Matches[2]; New = $Matches[3]; Similarity = [int]$Matches[1] } }
        }
    }

    # The projects whose project file git sees renamed, src/<Old>/<Old>.csproj to src/<New>/<New>.csproj.
    function ProjectRenames([object[]]$fileRenames) {
        foreach ($rename in $fileRenames) {
            if ($rename.Old -match '^src/([^/]+)/\1\.csproj$') {
                $old = $Matches[1]
                if ($rename.New -match '^src/([^/]+)/\1\.csproj$') { [pscustomobject]@{ Old = $old; New = $Matches[1] } }
            }
        }
    }

    # A file of a commit, or of the working tree when the commit is empty.
    function SourceAt([string]$commit, [string]$path) {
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
    function SourceAtHead([string]$path) { SourceAt $Head $path }

    function ProjectsAtHead {
        if ($Head) { @(Invoke-Git ls-tree --name-only $Head src/) | ForEach-Object { ($_ -split '/')[1] } }
        else { @(Get-ChildItem (Join-Path $script:CompzeSrcRoot '*') -Directory | ForEach-Object Name) }
    }

    # Whether the project is a package that releases publish (.github/scripts/lib/CompzeVersion.ps1).
    function IsPublishedPackage([string]$project) {
        $projectFile = SourceAtHead "src/$project/$project.csproj"
        $projectFile -and (GetPublishedVersionOfProject $projectFile (ReadCompzeVersion (SourceAtHead $script:CompzeVersionFile)))
    }

    function MatchingProjects([string[]]$names) {
        $names | Sort-Object -Unique | Where-Object { $name = $_; $Projects | Where-Object { $name -like $_ } }
    }

    function ProjectsToCompareWithTheMergeBase([string]$mergeBase) {
        if (-not $Projects) { return @(ChangedProjects $mergeBase) }
        $baseProjects = @(Invoke-Git ls-tree --name-only $mergeBase src/) | ForEach-Object { ($_ -split '/')[1] }
        MatchingProjects (@($baseProjects) + @(ProjectsAtHead))
    }

    # The packages changed since their last release, or never released; or those Projects names. Each one's last release
    # tag goes into releaseTags, $null for one never released.
    function ProjectsToCompareWithTheirRelease([string]$headCommit, $releaseTags) {
        $candidates = if ($Projects) { @(MatchingProjects @(ProjectsAtHead)) } else { @(ProjectsAtHead | Where-Object { $_ -like 'Compze.*' -and (IsPublishedPackage $_) }) }
        foreach ($project in $candidates) {
            $releaseTag = LastReleaseTagOf $project $headCommit
            if ($Projects -or -not $releaseTag -or @(ChangedPaths $releaseTag @("src/$project")).Count -gt 0) {
                $releaseTags[$project] = $releaseTag
                $project
            }
        }
    }

    function LastReleaseTagOf([string]$project, [string]$headCommit) {
        Get-LastReleaseTagBefore -PackageId $project -Commit $headCommit -IncludeTagsOfTheCommit:(-not $Head)
    }

    function CheckOut([string]$commit, [string]$folder) {
        Invoke-Git worktree add --detach --quiet $folder $commit | Out-Null
        $folder
    }

    function Remove-CheckOut([string]$folder) {
        if (Test-Path $folder) { & git -C $script:CompzeRoot worktree remove --force $folder 2>$null | Out-Null }
    }

    # A declaration per public and protected type and member of the side's projects, keyed by DocFX's uid. A project that doesn't
    # exist on the side, such as one the branch adds, has none.
    function PublicApiOf([string]$root, [string[]]$projectNames, [string]$workFolder) {
        $existing = @($projectNames | Where-Object { Test-Path (Join-Path $root "src/$_/$_.csproj") })
        if ($existing.Count -eq 0) { return @{} }

        BuildProjectsTogether $root $existing $workFolder

        $api = ItemsInFolder (DocfxMetadata $root $existing (Join-Path $workFolder 'public') $false)
        $everything = ItemsInFolder (DocfxMetadata $root $existing (Join-Path $workFolder 'everything') $true)
        AddImplicitConstructors $api $everything
        foreach ($item in $api.Values) {
            if ($item.SourcePath) { $item.SourcePath = [System.IO.Path]::GetRelativePath($root, $item.SourcePath) -replace '\\', '/' }
        }
        AddExtensionBlockMembers $api @($existing | ForEach-Object { BuiltAssembly $root $_ })
        $api
    }

    # Give restore and build the same entry points. A solution of just these csprojs would make FlexRef
    # take the dependencies outside the selection from packages, losing the revision's own code.
    function BuildProjectsTogether([string]$root, [string[]]$projects, [string]$folder) {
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
    function BuiltAssembly([string]$root, [string]$project) {
        $assembly = Get-ChildItem -Path (Join-Path $root "src/$project/bin/Debug") -Filter "$project.dll" -Recurse -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
        if (-not $assembly) { throw "Building $project in $root wrote no $project.dll under src/$project/bin/Debug." }
        $assembly.FullName
    }

    # The folder of DocFX's metadata files for the projects. With the private members, it has the internal and private
    # ones too, constructors included.
    function DocfxMetadata([string]$root, [string[]]$projects, [string]$folder, [bool]$withPrivateMembers) {
        New-Item -ItemType Directory -Force $folder | Out-Null
        $docfxJson = @{
            metadata = @(@{
                src                   = @(@{ src = (Join-Path $root 'src'); files = @($projects | ForEach-Object { "$_/$_.csproj" }) })
                dest                  = 'api'
                outputFormat          = 'mref'
                includePrivateMembers = $withPrivateMembers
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

    function ItemsInFolder([string]$folder) {
        $items = @{}
        Get-ChildItem $folder -Filter '*.yml' | Where-Object Name -ne 'toc.yml' |
            ForEach-Object { foreach ($item in (ItemsOf $_.FullName)) { $items[$item.Uid] = $item } }
        $items
    }

    function NewItem([string]$uid) {
        [pscustomobject]@{ Uid = $uid; Kind = ''; Parent = ''; FullName = ''; Assembly = ''; Namespace = ''; SourcePath = ''; Declaration = ''; IsExtensionMember = $false; IsExtensionBlockMember = $false }
    }

    # DocFX lists only the constructors a class declares, and only the public and protected ones unless asked for the
    # private members too. A public class that declares none, of any accessibility, has the one C# gives it: public, or
    # protected in an abstract class.
    function AddImplicitConstructors([hashtable]$api, [hashtable]$everything) {
        $classesWithConstructors = @{}
        $everything.Values | Where-Object Kind -eq 'Constructor' | ForEach-Object { $classesWithConstructors[$_.Parent] = $true }
        $classesWithout = @($api.Values | Where-Object { $_.Kind -eq 'Class' -and (WithoutAttributes $_.Declaration) -notmatch '\bstatic\b[^:]*\bclass\b' -and -not $classesWithConstructors.ContainsKey($_.Uid) })
        foreach ($class in $classesWithout) {
            $accessibility = if ((WithoutAttributes $class.Declaration) -match '\babstract\b[^:]*\bclass\b') { 'protected' } else { 'public' }
            $simpleName = (($class.FullName -replace '<[^<>]*>$', '') -split '\.')[-1]
            $constructor = NewItem "$($class.Uid).#ctor"
            $constructor.Kind = 'Constructor'; $constructor.Parent = $class.Uid; $constructor.Assembly = $class.Assembly; $constructor.Namespace = $class.Namespace
            $constructor.Declaration = "$accessibility $simpleName() (implicit)"
            $api[$constructor.Uid] = $constructor
        }
    }

    # DocFX skips the members of C# 14 extension blocks: its pull request 10943 made it skip them rather than fail. So they are
    # read from the built assemblies, by Internals/ExtensionBlockMembers.cs, and added as members of the static class that
    # declares them, with a declaration such as extension(IScopeFactory @this) void ExecuteUnitOfWork(Action<IUnitOfWorkResolver> action).
    # A static class DocFX doesn't list is added with them.
    function AddExtensionBlockMembers([hashtable]$api, [string[]]$assemblies) {
        $lines = & dotnet run --file (Join-Path $PSScriptRoot 'ExtensionBlockMembers.cs') -- @assemblies 2>&1
        if ($LASTEXITCODE -ne 0) { throw "Reading the extension blocks of $($assemblies -join ', ') failed:`n$($lines -join "`n")" }
        foreach ($line in $lines) {
            $assembly, $classUid, $key, $kind, $declaration = "$line" -split "`t", 5
            if (-not $api.ContainsKey($classUid)) {
                $class = NewItem $classUid
                $class.Kind = 'Class'; $class.FullName = $classUid; $class.Assembly = $assembly; $class.Namespace = $classUid -replace '\.[^.]+$', ''
                $class.Declaration = "public static class $(($classUid -split '\.')[-1])"
                $api[$classUid] = $class
            }
            $member = NewItem "$classUid.$key"
            $member.Kind = $kind; $member.Parent = $classUid; $member.Assembly = $assembly; $member.Namespace = $api[$classUid].Namespace
            $member.Declaration = $declaration; $member.IsExtensionMember = $true; $member.IsExtensionBlockMember = $true
            $api[$member.Uid] = $member
        }
    }

    # A declaration without the attributes in front of it, such as [Obsolete("...")].
    function WithoutAttributes([string]$declaration) { $declaration -replace '^(\[(?:[^\]"]|"(?:[^"\\]|\\.)*")*\]\s*)+', '' }

    # The types and members a DocFX metadata file describes. It reads the few fields it needs line by line, which keeps
    # the command free of a YAML module.
    function ItemsOf([string]$ymlFile) {
        $lines = Get-Content -LiteralPath $ymlFile

        # A line of a declaration that goes on over several lines: indented under it, or blank between such lines, as
        # between an attribute and what it's on.
        function IsContinuation([int]$lineIndex) {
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
                $item = NewItem (Unquote $Matches[1])
                $items.Add($item)
                $inAssemblies = $false
                $inSource = $false
                continue
            }
            if (-not $item) { continue }
            if ($inAssemblies -and $line -match '^  - (.+)$') { if (-not $item.Assembly) { $item.Assembly = $Matches[1] }; continue }
            $inAssemblies = $line -eq '  assemblies:'
            if ($line -match '^  \S') { $inSource = $line -eq '  source:' }
            elseif ($inSource -and $line -match '^    path: (.+)$') { $item.SourcePath = Unquote $Matches[1]; continue }
            if ($line -match '^  type: (.+)$') { $item.Kind = $Matches[1] }
            elseif ($line -eq '  isExtensionMethod: true') { $item.IsExtensionMember = $true }
            elseif ($line -match '^  parent: (.+)$') { $item.Parent = Unquote $Matches[1] }
            elseif ($line -match '^  fullName: (.+)$') { $item.FullName = Unquote $Matches[1] }
            elseif ($line -match '^  namespace: (.+)$') { $item.Namespace = Unquote $Matches[1] }
            elseif ($line -match '^    content: (.*)$' -and $lines[$index - 1] -eq '  syntax:') {
                $value = $Matches[1]
                $continuation = [System.Collections.Generic.List[string]]::new()
                while (IsContinuation ($index + 1)) {
                    $index++
                    if ($lines[$index]) { $continuation.Add($lines[$index].Trim()) }
                }
                if ($value -match '^[|>][-+]?$') { $value = $continuation -join ' ' }
                elseif ($continuation.Count -gt 0) { $value = (@($value) + $continuation) -join ' ' }
                $item.Declaration = (Unquote $value) -replace '\s+', ' '
            }
        }
        $items | Where-Object { $_.Kind -ne 'Namespace' }
    }

    function Unquote([string]$value) {
        if ($value -match "^'(.*)'$") { return $Matches[1] -replace "''", "'" }
        if ($value -match '^"(.*)"$') { return $Matches[1] -replace '\\"', '"' -replace '\\n', ' ' -replace '\\\\', '\' }
        $value
    }

    function IsType($item) { $item.Kind -in 'Class', 'Struct', 'Interface', 'Enum', 'Delegate' }

    function TypesOf([hashtable]$api) {
        $types = @{}
        foreach ($item in $api.Values) { if (IsType $item) { $types[$item.Uid] = $item } }
        $types
    }

    # The members of each type, by the type's uid.
    function MembersByType([hashtable]$api) {
        $members = @{}
        foreach ($item in $api.Values) {
            if (IsType $item) { continue }
            if (-not $members.ContainsKey($item.Parent)) { $members[$item.Parent] = [System.Collections.Generic.List[object]]::new() }
            $members[$item.Parent].Add($item)
        }
        $members
    }

    # The members of the type of the uid, none for a type with none.
    function MembersOf([hashtable]$membersByType, [string]$typeUid) { if ($membersByType.ContainsKey($typeUid)) { $membersByType[$typeUid] } }

    # A type's name in its namespace, as in its uid: with the outer types of a nested type, and the arity of a generic one,
    # such as TeventStoreApi.TommandApi.AddTaggregate`1.
    function NameInNamespace($type) {
        if ($type.Namespace -and $type.Uid.StartsWith("$($type.Namespace).", [System.StringComparison]::Ordinal)) { return $type.Uid.Substring($type.Namespace.Length + 1) }
        $type.Uid
    }

    # A type's own name, without its namespace and outer types, as in its uid: AddTaggregate`1.
    function OwnName($type) { ((NameInNamespace $type) -split '\.')[-1] }

    # A type's own name as C# writes it in a declaration, without the arity: AddTaggregate.
    function SimpleName($type) { (OwnName $type) -replace '`\d+$', '' }

    function TypePair($baseType, $headType, [string]$evidence) { [pscustomobject]@{ Base = $baseType; Head = $headType; Evidence = $evidence } }

    # Each removed type paired with the added type that is the same type, moved to another namespace or project, or
    # renamed, as far as the evidence C-Compare-PublicApi's help lists shows it.
    function PairedTypes([hashtable]$baseTypes, [hashtable]$headTypes, [object[]]$fileRenames) {
        $pairs = [System.Collections.Generic.List[object]]::new()
        foreach ($uid in @($baseTypes.Keys | Where-Object { $headTypes.ContainsKey($_) -and $baseTypes[$_].Assembly -ne $headTypes[$_].Assembly } | Sort-Object)) {
            $pairs.Add((TypePair $baseTypes[$uid] $headTypes[$uid] 'the same full name'))
        }
        $removed = @{}; foreach ($type in $baseTypes.Values) { if (-not $headTypes.ContainsKey($type.Uid)) { $removed[$type.Uid] = $type } }
        $added = @{}; foreach ($type in $headTypes.Values) { if (-not $baseTypes.ContainsKey($type.Uid)) { $added[$type.Uid] = $type } }
        $projectRenames = @(ProjectRenames $fileRenames)

        function AddUnambiguous([object[]]$proposals) {
            foreach ($pair in (Unambiguous $proposals)) {
                $pairs.Add($pair)
                $removed.Remove($pair.Base.Uid)
                $added.Remove($pair.Head.Uid)
            }
        }

        do {
            $pairedBefore = $pairs.Count
            AddUnambiguous @(ProposalsByFile $removed $added $fileRenames $pairs)
            AddUnambiguous @(ProposalsByNamespace $removed $added $projectRenames $pairs)
        } while ($pairs.Count -gt $pairedBefore)
        $pairs
    }

    # The proposed pairs in which neither type is proposed with another: the first evidence given for each.
    function Unambiguous([object[]]$proposals) {
        $distinct = @($proposals | Group-Object { "$($_.Base.Uid)|$($_.Head.Uid)" } | ForEach-Object { $_.Group[0] })
        $proposalsOfBase = @{}; $proposalsOfHead = @{}
        foreach ($proposal in $distinct) { $proposalsOfBase[$proposal.Base.Uid] += 1; $proposalsOfHead[$proposal.Head.Uid] += 1 }
        $distinct | Where-Object { $proposalsOfBase[$_.Base.Uid] -eq 1 -and $proposalsOfHead[$_.Head.Uid] -eq 1 }
    }

    # Pairs proposed by the files that declare the types: a file git sees renamed, a file with the same path on both sides,
    # or the files of two types already paired. In them, the types of the same name pair, and then the one type left
    # unpaired on each side, if there is one.
    function ProposalsByFile([hashtable]$removed, [hashtable]$added, [object[]]$fileRenames, $pairs) {
        $filePairs = [ordered]@{}
        function AddFilePair([string]$old, [string]$new, [string]$description) {
            if ($old -and $new -and -not $filePairs.Contains("$old|$new")) { $filePairs["$old|$new"] = [pscustomobject]@{ Old = $old; New = $new; Description = $description } }
        }
        foreach ($rename in $fileRenames) { AddFilePair $rename.Old $rename.New "``$($rename.Old)``, and in ``$($rename.New)``, which git sees as its rename ($($rename.Similarity)% similar)" }
        foreach ($pair in $pairs) { AddFilePair $pair.Base.SourcePath $pair.Head.SourcePath "``$($pair.Base.SourcePath)``, and in ``$($pair.Head.SourcePath)``, the files of ``$(NameInNamespace $pair.Base)`` and ``$(NameInNamespace $pair.Head)``, which are paired" }
        foreach ($type in $removed.Values) { AddFilePair $type.SourcePath $type.SourcePath "``$($type.SourcePath)``, on both sides" }

        foreach ($filePair in $filePairs.Values) {
            $before = @($removed.Values | Where-Object SourcePath -eq $filePair.Old)
            $after = @($added.Values | Where-Object SourcePath -eq $filePair.New)
            if ($before.Count -eq 0 -or $after.Count -eq 0) { continue }
            $byName = @(foreach ($type in $before) {
                $sameName = @($after | Where-Object { (OwnName $_) -ceq (OwnName $type) })
                if ($sameName.Count -eq 1) { TypePair $type $sameName[0] "its file: the type of the same name in $($filePair.Description)" }
            })
            $byName
            $beforeLeft = @($before | Where-Object { $_.Uid -notin $byName.Base.Uid })
            $afterLeft = @($after | Where-Object { $_.Uid -notin $byName.Head.Uid })
            if ($beforeLeft.Count -eq 1 -and $afterLeft.Count -eq 1) { TypePair $beforeLeft[0] $afterLeft[0] "its file: the one type left unpaired in $($filePair.Description)" }
        }
    }

    # Pairs proposed by the moves of namespaces: a project's rename moves the namespaces under the project's name, and a
    # type already paired moves its own. A removed type pairs with the added type in the namespace it moved to that has its
    # name, or its name renamed as the namespace was.
    function ProposalsByNamespace([hashtable]$removed, [hashtable]$added, [object[]]$projectRenames, $pairs) {
        $moves = [ordered]@{}
        function AddMove([string]$old, [string]$new, [string]$description) {
            if ($old -and $new -and $old -cne $new -and -not $moves.Contains("$old|$new")) { $moves["$old|$new"] = [pscustomobject]@{ Old = $old; New = $new; Description = $description } }
        }
        foreach ($rename in $projectRenames) { AddMove $rename.Old $rename.New "the rename of the project $($rename.Old) to $($rename.New)" }
        foreach ($pair in $pairs) { AddMove $pair.Base.Namespace $pair.Head.Namespace "the move of ``$($pair.Base.FullName)`` to ``$($pair.Head.FullName)``" }

        foreach ($type in $removed.Values) {
            foreach ($move in ($moves.Values | Sort-Object { $_.Old.Length } -Descending)) {
                if ($type.Namespace -cne $move.Old -and -not $type.Namespace.StartsWith("$($move.Old).", [System.StringComparison]::Ordinal)) { continue }
                $namespace = $move.New + $type.Namespace.Substring($move.Old.Length)
                $name = NameInNamespace $type
                $evidence = "its namespace's move from ``$($type.Namespace)`` to ``$namespace``, shown by $($move.Description)"
                if ($added.ContainsKey("$namespace.$name")) { TypePair $type $added["$namespace.$name"] $evidence }
                $segment = RenamedSegment $move
                if (-not $segment) { continue }
                $renamedName = $name -creplace "$([regex]::Escape($segment.Old))(?![a-z])", $segment.New
                if ($renamedName -cne $name -and $added.ContainsKey("$namespace.$renamedName")) {
                    TypePair $type $added["$namespace.$renamedName"] "$evidence, with $($segment.Old) renamed $($segment.New) in its name too"
                }
            }
        }
    }

    # The one segment of a namespace that a move renames, such as StateStore to MemoryImageStateStore. None when the move
    # changes more than one segment, or the number of them.
    function RenamedSegment($move) {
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
    function NamesOnTheHeadSide([object[]]$pairs) {
        $uids = @{}; $simpleNames = @{}
        foreach ($pair in $pairs) {
            $uidBefore = $pair.Base.Uid -replace '`\d+$', ''; $uidNow = $pair.Head.Uid -replace '`\d+$', ''
            if ($uidBefore -cne $uidNow) { $uids[$uidBefore] = $uidNow }
            $simpleNameBefore = SimpleName $pair.Base; $simpleNameNow = SimpleName $pair.Head
            if ($simpleNameBefore -cne $simpleNameNow) { $simpleNames[$simpleNameBefore] = $simpleNameNow }
        }
        [pscustomobject]@{
            Uids              = $uids
            UidPattern        = Alternation $uids.Keys '(?<![\w.`])' '(?!\w)'
            SimpleNames       = $simpleNames
            SimpleNamePattern = Alternation $simpleNames.Keys '\b' '\b'
        }
    }

    # A regular expression that matches any of the names, the longest first.
    function Alternation([string[]]$names, [string]$before, [string]$after) {
        if (-not $names) { return '' }
        "$before(?:$(($names | Sort-Object Length -Descending | ForEach-Object { [regex]::Escape($_) }) -join '|'))$after"
    }

    function WithNamesOnTheHeadSide([string]$text, [string]$pattern, [hashtable]$names) {
        if (-not $pattern) { return $text }
        $text -creplace $pattern, { $names[$_.Value] }
    }

    # A type's declaration with the types it derives from and implements, after its ' : ', in ordinal order. They are a set:
    # DocFX lists them in an order that follows the internal interfaces the type implements too, so a type that implements
    # one more internal interface can list the same public ones in another order, which changes nothing a consumer compiles
    # against. A generic type's constraints, from its ' where ', keep their place.
    function WithItsBaseTypesInOrder([string]$declaration) {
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

        [string[]]$baseTypes = @(SplitAtTopLevelCommas $declaration.Substring($baseTypesStart, $baseTypesEnd - $baseTypesStart))
        [Array]::Sort($baseTypes, [System.StringComparer]::Ordinal)
        $declaration.Substring(0, $baseTypesStart) + ($baseTypes -join ', ') + $declaration.Substring($baseTypesEnd)
    }

    # The parts of a list of types separated by its commas that aren't within a type's type arguments, trimmed.
    function SplitAtTopLevelCommas([string]$list) {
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
    function MemberKey($member, $type) {
        if ($member.Uid.StartsWith($type.Uid, [System.StringComparison]::Ordinal)) { return $member.Uid.Substring($type.Uid.Length) }
        $member.Uid
    }

    # A base-side member's key, read with the paired types' names on the head side: an extension block member's key names
    # types by their simple names, as its declaration does.
    function KeyOnTheHeadSide($member, $type, $headSideNames) {
        $key = WithNamesOnTheHeadSide (MemberKey $member $type) $headSideNames.UidPattern $headSideNames.Uids
        if ($member.IsExtensionBlockMember) { $key = WithNamesOnTheHeadSide $key $headSideNames.SimpleNamePattern $headSideNames.SimpleNames }
        $key
    }

    function MemberChange([string]$change, $before, $now) { [pscustomobject]@{ Change = $change; Before = $before; Now = $now } }

    # What changed in a type that is on both sides: its declaration, and its members added, removed and changed. The base
    # side is read with the paired types' names on the head side.
    function TypeChanges($baseType, $headType, [hashtable]$baseMembers, [hashtable]$headMembers, $headSideNames) {
        # Whether the declarations differ, as read by $readAs, the base side's also with the paired types' names on the head side.
        function Differs([string]$declarationBefore, [string]$declarationNow, [scriptblock]$readAs = { param($declaration) $declaration }) {
            $now = & $readAs $declarationNow
            (& $readAs $declarationBefore) -cne $now -and (& $readAs (WithNamesOnTheHeadSide $declarationBefore $headSideNames.SimpleNamePattern $headSideNames.SimpleNames)) -cne $now
        }

        $declaration = if (Differs $baseType.Declaration $headType.Declaration ${function:WithItsBaseTypesInOrder}) { [pscustomobject]@{ Before = $baseType; Now = $headType } } else { $null }
        $members = [System.Collections.Generic.List[object]]::new()
        $before = @{}; foreach ($member in $baseMembers[$baseType.Uid]) { $before[(KeyOnTheHeadSide $member $baseType $headSideNames)] = $member }
        $now = @{}; foreach ($member in $headMembers[$headType.Uid]) { $now[(MemberKey $member $headType)] = $member }
        foreach ($entry in ($before.GetEnumerator() | Sort-Object { $_.Value.Declaration })) {
            if (-not $now.ContainsKey($entry.Key)) { $members.Add((MemberChange 'removed' $entry.Value $null)) }
            elseif (Differs $entry.Value.Declaration $now[$entry.Key].Declaration) { $members.Add((MemberChange 'changed' $entry.Value $now[$entry.Key])) }
        }
        foreach ($entry in ($now.GetEnumerator() | Sort-Object { $_.Value.Declaration })) {
            if (-not $before.ContainsKey($entry.Key)) { $members.Add((MemberChange 'added' $null $entry.Value)) }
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

    function Comparison([hashtable]$baseApi, [hashtable]$headApi, [string[]]$projectNames, [object[]]$fileRenames) {
        $baseTypes = TypesOf $baseApi; $headTypes = TypesOf $headApi
        $baseMembers = MembersByType $baseApi; $headMembers = MembersByType $headApi
        $pairs = @(PairedTypes $baseTypes $headTypes $fileRenames)
        $paired = @{}; foreach ($pair in $pairs) { $paired["base|$($pair.Base.Uid)"] = $true; $paired["head|$($pair.Head.Uid)"] = $true }
        $headSideNames = NamesOnTheHeadSide $pairs

        $changedProjects = [System.Collections.Generic.List[object]]::new()
        $unchanged = [System.Collections.Generic.List[string]]::new()
        foreach ($project in $projectNames) {
            $addedTypes = @($headTypes.Values | Where-Object { $_.Assembly -eq $project -and -not $baseTypes.ContainsKey($_.Uid) -and -not $paired["head|$($_.Uid)"] } | Sort-Object FullName |
                ForEach-Object { [pscustomobject]@{ Type = $_; Members = @(MembersOf $headMembers $_.Uid | Sort-Object Declaration) } })
            $removedTypes = @($baseTypes.Values | Where-Object { $_.Assembly -eq $project -and -not $headTypes.ContainsKey($_.Uid) -and -not $paired["base|$($_.Uid)"] } | Sort-Object FullName |
                ForEach-Object { [pscustomobject]@{ Type = $_; Members = @(MembersOf $baseMembers $_.Uid | Sort-Object Declaration) } })
            $keptTypeUids = @($headTypes.Values | Where-Object { $_.Assembly -eq $project -and $baseTypes.ContainsKey($_.Uid) -and $baseTypes[$_.Uid].Assembly -eq $project } | ForEach-Object Uid | Sort-Object)
            $projectsMovedTo = @($pairs | Where-Object { $_.Base.Assembly -eq $project -and $_.Head.Assembly -ne $project } | ForEach-Object { $_.Head.Assembly })

            $changedTypes = @(foreach ($typeUid in $keptTypeUids) {
                $changes = TypeChanges $baseTypes[$typeUid] $headTypes[$typeUid] $baseMembers $headMembers $headSideNames
                if (-not $changes.IsEmpty) { [pscustomobject]@{ Type = $headTypes[$typeUid]; Changes = $changes; MembersNow = @(MembersOf $headMembers $typeUid) } }
            })
            $moves = @($pairs | Where-Object { $_.Head.Assembly -eq $project } | Sort-Object { $_.Head.FullName } | ForEach-Object {
                [pscustomobject]@{ Base = $_.Base; Head = $_.Head; Evidence = $_.Evidence; Changes = (TypeChanges $_.Base $_.Head $baseMembers $headMembers $headSideNames); MembersNow = @(MembersOf $headMembers $_.Head.Uid) }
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
        $projectNames = @(ProjectsToCompareWithTheirRelease $headCommit $releaseTags)
        $baseSides = @($projectNames | Where-Object { $releaseTags[$_] } | Group-Object { (Invoke-Git rev-parse "$($releaseTags[$_])^{commit}").Trim() } |
            ForEach-Object { [pscustomobject]@{ Commit = $_.Name; Projects = @($_.Group) } })
        $description = "$headDescription, against each package's last release"
    } else {
        $mergeBase = (Invoke-Git merge-base $Base $headRef).Trim()
        $projectNames = @(ProjectsToCompareWithTheMergeBase $mergeBase)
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
            $sideApi = PublicApiOf (CheckOut $side.Commit $baseFolders[$index]) $side.Projects (Join-Path $workRoot "base-$index-docfx")
            foreach ($entry in $sideApi.GetEnumerator()) { $baseApi[$entry.Key] = $entry.Value }
            foreach ($rename in @(FileRenames $side.Commit)) { $fileRenames.Add($rename) }
        }
        $headRoot = if ($Head) { CheckOut $headCommit $headFolder } else { $script:CompzeRoot }
        $headApi = PublicApiOf $headRoot $projectNames (Join-Path $workRoot 'head-docfx')

        $comparison = Comparison $baseApi $headApi $projectNames $fileRenames.ToArray()
        [pscustomobject]@{ Description = $description; Releases = $releaseTags; Projects = $comparison.Projects; Unchanged = $comparison.Unchanged }
    }
    finally {
        foreach ($folder in $baseFolders) { Remove-CheckOut $folder }
        Remove-CheckOut $headFolder
        if (Test-Path $workRoot) { Remove-Item -Recurse -Force $workRoot }
        & git -C $script:CompzeRoot worktree prune
    }
}
