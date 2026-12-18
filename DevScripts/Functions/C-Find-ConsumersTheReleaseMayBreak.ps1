# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Find-ConsumersTheReleaseMayBreak {
    <#
    .SYNOPSIS
    Lists what a release removes or changes in its packages' public API that can break a consumer's build, and where the consumers on this machine use each

    .DESCRIPTION
    For telling the consumers what a release changes for them, checked against what they use rather than read from the
    changelogs: Deskmancer's upgrade to Compze.DependencyInjection 0.16 broke on ComponentRegistrar, which the release made
    internal, when the announcement had said that Deskmancer needed no change.

    The release is the packages whose version at the commit is not one released before it: each released package is
    compared with its last release, as C-Compare-PublicApi -SinceRelease compares it, which builds them, each with the
    projects it references, at both commits, with -MaxCpuCount MSBuild nodes. A
    package never released before can break nothing, and is only named.

    What can break a consumer's build:
    - a type removed, made internal included, or moved to another namespace or project, or renamed;
    - a type whose declaration changed, such as its base types, constraints or modifiers;
    - a member removed, or whose declaration changed, a method's parameters included, which C-Compare-PublicApi lists as
      one removed and one added;
    - a member added to an interface, which breaks a consumer's class that implements the interface unless the member
      has a default implementation, which DocFX's declarations don't show; and an abstract member added to a class, which
      breaks a consumer's class that derives from it.
    A removed type stands for its members, except for extensions: a consumer can use an extension without spelling its declaring type.

    Where a consumer uses each is found from the lines that spell its simple name, in the files git tracks in the
    consumer's main checkout, its working tree: .cs, .xaml, .axaml, .razor and .cshtml files, a whole word, as git grep -w
    finds it. Of them, the uses are:
    - of a type or an extension member: every line;
    - of a constructor: the lines that create an instance, new Thing(...), and those that declare a type deriving from
      it. When the type has a constructor without parameters on the head side, new Thing() still compiles, and is no use;
    - of a member added to an interface, or an abstract member added to a class: the lines that declare a type deriving
      from or implementing the type;
    - of any other member, such as a method, by its name or, for an operator or an indexer, by its type's: the lines in
      the files that spell its type's simple name too. The report lists the lines in the other files apart: they are more
      likely another type's member of the same name, but a file reaches a member without spelling its type, as through
      var.
    A name that other code uses too still finds that code: the report shows each line for a reader to judge.
    A type deriving from another is found only where its declaration names the other on the same line.

    Consumers are the repositories whose tracked project files reference a package of the release, or a package of this
    repository that depends on one, directly or through others: those that only reference packages of other repositories,
    such as Compze.Utilities', are named, and not searched. Each consumer's package references are read from its working
    tree, as the uses are.

    .PARAMETER Commit
    The release's commit. Defaults to HEAD, the branch's head: the commit with the release prepared. A release commit that
    Create Releases has already released and tagged works as well.

    .PARAMETER Repositories
    The repositories to search. Defaults to the main checkouts of the repositories beside Compze's main checkout
    (Get-RepositoriesBesideCompze).

    .PARAMETER OutFile
    Where to write the report, as Markdown. Defaults to writing it to the output.

    .PARAMETER MaxCpuCount
    How many MSBuild nodes each package's build uses: C-Compare-PublicApi's -MaxCpuCount. By default 8, or one for each
    logical processor on a machine with fewer. MSBuild keeps them for later builds unless the environment variable
    MSBUILDDISABLENODEREUSE is 1.

    .EXAMPLE
    C-Find-ConsumersTheReleaseMayBreak -OutFile $env:TEMP\consumers-the-release-may-break.md

    .EXAMPLE
    C-Find-ConsumersTheReleaseMayBreak -Commit Compze.DependencyInjection/v0.16.0-alpha

    What the release that published Compze.DependencyInjection 0.16.0-alpha changed for the consumers as they are now.
    #>
    [CmdletBinding()]
    param(
        [string]$Commit = 'HEAD',
        [string[]]$Repositories,
        [string]$OutFile,
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )

    $ErrorActionPreference = 'Stop'
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")

    # The files a use of a type or member can be in.
    $sourcePathspecs = @('*.cs', '*.xaml', '*.axaml', '*.razor', '*.cshtml')

    # The projects under src at the commit, each with its version, $null for one that isn't published, and the other projects
    # under src that its project file references, as a project or as a package.
    function PackagesAt([string]$commit) {
        $projects = @(git -C $script:CompzeRoot ls-tree --name-only $commit src/ | ForEach-Object { ($_ -split '/')[1] })
        $projectFiles = Read-CompzeFilesAtRevision -Revision $commit -Path @(@($projects | ForEach-Object { "src/$_/$_.csproj" }) + $script:CompzeVersionFile)
        $compzeVersion = ReadCompzeVersion ($projectFiles[$script:CompzeVersionFile] -join "`n")
        foreach ($project in $projects) {
            $lines = $projectFiles["src/$project/$project.csproj"]
            if (-not $lines) { continue }
            $text = $lines -join "`n"
            $references = @([regex]::Matches($text, '(?:Include="(?:[^"]*[\\/])?(Compze\.[A-Za-z0-9.]+?)(?:\.csproj)?")') | ForEach-Object { $_.Groups[1].Value } |
                Where-Object { $_ -ne $project -and $projects -contains $_ } | Sort-Object -Unique)
            [pscustomobject]@{ PackageId = $project; Version = (GetPublishedVersionOfProject $text $compzeVersion); References = $references }
        }
    }

    # Each project with the projects that depend on it, directly or through others, itself included.
    function DependentsOfEachProject([object[]]$packages) {
        $dependents = @{}
        foreach ($package in $packages) { $dependents[$package.PackageId] = [System.Collections.Generic.HashSet[string]]::new([string[]]@($package.PackageId)) }
        do {
            $grew = $false
            foreach ($package in $packages) {
                foreach ($reference in $package.References) {
                    foreach ($dependent in @($dependents[$package.PackageId])) { if ($dependents[$reference].Add($dependent)) { $grew = $true } }
                }
            }
        } while ($grew)
        $dependents
    }

    # A repository, with the Compze packages its tracked project files reference.
    function Consumer([string]$path) {
        $references = @(git -C $path grep -h -o -I -E 'Include="Compze\.[A-Za-z0-9.]+"' -- '*.csproj' '*.props' '*.targets' 2>$null |
            ForEach-Object { $_ -replace '^Include="|"$', '' } | Sort-Object -Unique)
        [pscustomobject]@{
            Name       = Split-Path -Leaf $path
            Path       = $path
            Head       = (git -C $path rev-parse --short HEAD 2>$null)
            References = $references
        }
    }

    # A type's simple name: without its namespace, the types it is nested in, and its arity.
    function SimpleNameOf($type) {
        $nameInNamespace = if ($type.Namespace -and $type.Uid.StartsWith("$($type.Namespace).", [System.StringComparison]::Ordinal)) { $type.Uid.Substring($type.Namespace.Length + 1) } else { $type.Uid }
        ($nameInNamespace -split '\.')[-1] -replace '`\d+$', ''
    }

    # What a use of a member spells: the member's name, or its type's for a constructor, an operator or an indexer.
    function SpelledNameOf($member, $type) {
        $key = if ($member.Uid.StartsWith($type.Uid, [System.StringComparison]::Ordinal)) { $member.Uid.Substring($type.Uid.Length) } else { $member.Uid }
        if ($member.IsExtensionBlockMember) { return ($key -replace '^[^|]*\|(static )?', '') -replace '(``\d+)?\(.*$', '' }
        $name = (($key -replace '\(.*$', '') -replace '^\.', '') -replace '``\d+$', ''
        if ($member.Kind -in 'Constructor', 'Operator' -or $name -eq '#ctor' -or $name -like 'op_*' -or $member.Declaration -match '\bthis\[') { return SimpleNameOf $type }
        ($name -split '#')[-1]
    }

    # A change that can break a consumer's build, and how a use of it is searched for: Search is how a line that spells
    # SpelledName is told to use it (UsesOf). For a member, TypeName is its type's simple name.
    function BreakingChange([string]$kind, $type, $before, $now, [string]$spelledName, [string]$search) {
        [pscustomobject]@{
            Kind = $kind; Type = $type; Before = $before; Now = $now; SpelledName = $spelledName; Search = $search; TypeName = (SimpleNameOf $type)
            HasAParameterlessConstructorNow = $false; Uses = @(); UsesInFilesThatDoNotSpellTheType = @()
        }
    }

    # What the project's changes can break of a consumer's build.
    function BreakingChangesOf($project) {
        foreach ($removed in $project.RemovedTypes) {
            $type = $removed.Type
            BreakingChange 'type removed' $type $type $null (SimpleNameOf $type) 'the name'
            foreach ($member in $removed.Members | Where-Object IsExtensionMember) {
                BreakingChange 'member removed' $type $member $null (SpelledNameOf $member $type) 'the name'
            }
        }
        foreach ($move in $project.Moves) {
            BreakingChange 'type moved or renamed' $move.Base $move.Base $move.Head (SimpleNameOf $move.Base) 'the name'
            MemberChangesOf $move.Head $move.Changes $move.MembersNow
        }
        foreach ($changed in $project.ChangedTypes) {
            if ($changed.Changes.Declaration) { BreakingChange 'type changed' $changed.Type $changed.Changes.Declaration.Before $changed.Type (SimpleNameOf $changed.Type) 'the name' }
            MemberChangesOf $changed.Type $changed.Changes $changed.MembersNow
        }
    }

    function MemberChangesOf($type, $changes, [object[]]$membersNow) {
        $hasAParameterlessConstructorNow = [bool]@($membersNow | Where-Object { $_.Kind -eq 'Constructor' -and $_.Declaration -match '\(\)' })
        foreach ($member in $changes.Members) {
            $change = switch ($member.Change) {
                'removed' { BreakingChange 'member removed' $type $member.Before $null (SpelledNameOf $member.Before $type) (SearchOf $member.Before) }
                'changed' { BreakingChange 'member changed' $type $member.Before $member.Now (SpelledNameOf $member.Now $type) (SearchOf $member.Before) }
                'added' {
                    $addedToAnInterface = $type.Kind -eq 'Interface' -and -not $member.Now.IsExtensionBlockMember -and $member.Now.Declaration -notmatch '^(\[[^\]]*\]\s*)*static\b(?!\s+abstract)'
                    $abstractAddedToAClass = $type.Kind -eq 'Class' -and $member.Now.Declaration -match '\babstract\b'
                    if ($addedToAnInterface) { BreakingChange 'member added to an interface' $type $null $member.Now (SimpleNameOf $type) 'a derived type' }
                    elseif ($abstractAddedToAClass) { BreakingChange 'abstract member added' $type $null $member.Now (SimpleNameOf $type) 'a derived type' }
                }
            }
            if ($change) { $change.HasAParameterlessConstructorNow = $hasAParameterlessConstructorNow; $change }
        }
    }

    # How a use of the member is searched for: a constructor's by the type's instances created and the types derived from it,
    # an extension member's by its name, and any other member's by its name, in the files that spell its type first.
    function SearchOf($member) {
        if ($member.Kind -eq 'Constructor') { 'a constructor' }
        elseif ($member.IsExtensionMember) { 'the name' }
        else { 'a member' }
    }

    # The lines of the consumer's tracked source files that spell any of the names as a whole word.
    function LinesSpelling($consumer, [string[]]$names) {
        $patterns = @($names | Sort-Object -Unique | ForEach-Object { '-e'; $_ })
        $output = @(git -C $consumer.Path -c core.quotePath=false grep -n -I -w -F @patterns -- @sourcePathspecs 2>&1)
        if ($LASTEXITCODE -gt 1) { throw "Searching $($consumer.Path) failed:`n$($output -join "`n")" }
        foreach ($line in $output) {
            if ("$line" -match '^(?<path>[^:]+):(?<line>\d+):(?<text>.*)$') {
                [pscustomobject]@{ Consumer = $consumer.Name; Path = $Matches.path; Line = [int]$Matches.line; Text = $Matches.text.Trim() }
            }
        }
    }

    function Spells([string]$text, [string]$name) { $text -cmatch "(?<![A-Za-z0-9_])$([regex]::Escape($name))(?![A-Za-z0-9_])" }

    # A line that declares a type deriving from, or implementing, the type of the name: class C : Base, IThing.
    function DeclaresADerivedType([string]$text, [string]$name) {
        $text -cmatch "\b(class|struct|record|interface)\b[^{;=]*:[^{;=]*(?<![A-Za-z0-9_])$([regex]::Escape($name))(?![A-Za-z0-9_])"
    }

    # A line that creates an instance of the type of the name: new Thing(...). One with no arguments, new Thing(), still
    # compiles when the type has a constructor without parameters.
    function CreatesAnInstance([string]$text, [string]$name, [bool]$aCallWithoutArgumentsStillCompiles) {
        $escaped = [regex]::Escape($name)
        if ($text -cnotmatch "\bnew\s+$escaped\s*(<[^>]*>)?\s*\(") { return $false }
        -not $aCallWithoutArgumentsStillCompiles -or $text -cmatch "\bnew\s+$escaped\s*(<[^>]*>)?\s*\((?!\s*\))"
    }

    # Sorts the consumer's lines that spell the change's name into its Uses, and, for a member, those in files that don't
    # spell its type into UsesInFilesThatDoNotSpellTheType: such a line is more likely another type's member of the name.
    function AddUsesOf($change, [object[]]$lines) {
        $spelling = @($lines | Where-Object { Spells $_.Text $change.SpelledName })
        switch ($change.Search) {
            'the name' { $change.Uses += $spelling }
            'a derived type' { $change.Uses += @($spelling | Where-Object { DeclaresADerivedType $_.Text $change.SpelledName }) }
            'a constructor' {
                $change.Uses += @($spelling | Where-Object { (CreatesAnInstance $_.Text $change.SpelledName $change.HasAParameterlessConstructorNow) -or (DeclaresADerivedType $_.Text $change.SpelledName) })
            }
            'a member' {
                $filesThatSpellTheType = @($lines | Where-Object { Spells $_.Text $change.TypeName } | ForEach-Object Path | Sort-Object -Unique)
                $change.Uses += @($spelling | Where-Object { $filesThatSpellTheType -contains $_.Path })
                $change.UsesInFilesThatDoNotSpellTheType += @($spelling | Where-Object { $filesThatSpellTheType -notcontains $_.Path })
            }
        }
    }

    function Declaration($item) { if ($item) { "``$($item.Declaration)``" } else { '' } }

    function ChangeLine($change) {
        $what = switch ($change.Kind) {
            'type removed' { "``$($change.Before.FullName)``: $(Declaration $change.Before)" }
            'type moved or renamed' { "``$($change.Before.FullName)`` to ``$($change.Now.FullName)``" }
            'type changed' { "``$($change.Now.FullName)``: $(Declaration $change.Before), now $(Declaration $change.Now)" }
            'member removed' { "in ``$($change.Type.FullName)``: $(Declaration $change.Before)" }
            'member changed' { "in ``$($change.Type.FullName)``: $(Declaration $change.Before), now $(Declaration $change.Now)" }
            default { "in ``$($change.Type.FullName)``: $(Declaration $change.Now)" }
        }
        "- **$($change.Kind)** $what"
    }

    function LineCount([int]$count) { if ($count -eq 1) { '1 line' } else { "$count lines" } }

    # What was searched for: the lines that spell the name, or, of them, those that do what the search looks for.
    function SearchedFor($change) {
        $name = "``$($change.SpelledName)``"
        switch ($change.Search) {
            'a derived type' { "a type deriving from or implementing $name" }
            'a constructor' { "``new $($change.SpelledName)(``$(if ($change.HasAParameterlessConstructorNow) { ' with arguments' }), and a type deriving from $name" }
            'a member' { "$name in the files that spell ``$($change.TypeName)``" }
            default { $name }
        }
    }

    function UseLines([object[]]$uses, [string]$indentation) {
        foreach ($use in $uses) { "$indentation- $($use.Consumer) ``$($use.Path):$($use.Line)``: ``$($use.Text -replace '`', "'")``" }
    }

    $commitId = (git -C $script:CompzeRoot rev-parse "$Commit^{commit}")
    if ($LASTEXITCODE -ne 0) { throw "There is no commit $Commit." }
    $commitId = "$commitId".Trim()
    $packages = @(PackagesAt $commitId)
    $released = @(foreach ($package in $packages | Where-Object Version) {
        $releaseTag = Get-LastReleaseTagBefore -PackageId $package.PackageId -Commit $commitId
        if ($releaseTag -eq "$($package.PackageId)/v$($package.Version)") { continue }
        [pscustomobject]@{ PackageId = $package.PackageId; Version = $package.Version; LastRelease = $releaseTag }
    })
    $releasedBefore = @($released | Where-Object LastRelease)

    $comparison = if ($releasedBefore.Count -gt 0) { Get-PublicApiComparison -SinceRelease -Head $commitId -Projects @($releasedBefore.PackageId) -MaxCpuCount $MaxCpuCount } else { $null }
    $changesOfEachPackage = @{}
    foreach ($package in $released) { $changesOfEachPackage[$package.PackageId] = @() }
    foreach ($project in @(if ($comparison) { $comparison.Projects })) { $changesOfEachPackage[$project.Project] = @(BreakingChangesOf $project) }

    $dependents = DependentsOfEachProject $packages
    $consumers = @(foreach ($path in @(if ($Repositories) { $Repositories | ForEach-Object { (Resolve-Path $_).Path } } else { Get-RepositoriesBesideCompze })) { Consumer $path })
    $compzeConsumers = @($consumers | Where-Object { $_.References | Where-Object { $_ -like 'Compze.*' } })
    $consumersOfEachPackage = @{}
    foreach ($package in $released) {
        $consumersOfEachPackage[$package.PackageId] = @($compzeConsumers | Where-Object { $consumer = $_; @($dependents[$package.PackageId]) | Where-Object { $consumer.References -contains $_ } })
    }
    $searched = @($compzeConsumers | Where-Object { $consumer = $_; $released | Where-Object { $consumersOfEachPackage[$_.PackageId] -contains $consumer } })

    foreach ($consumer in $searched) {
        $changesToSearch = @(foreach ($package in $released) { if ($consumersOfEachPackage[$package.PackageId] -contains $consumer) { $changesOfEachPackage[$package.PackageId] } })
        if ($changesToSearch.Count -eq 0) { continue }
        $lines = @(LinesSpelling $consumer @(@($changesToSearch.SpelledName) + @($changesToSearch | Where-Object Search -eq 'a member' | ForEach-Object TypeName)))
        foreach ($change in $changesToSearch) { AddUsesOf $change $lines }
    }

    $report = [System.Collections.Generic.List[string]]::new()
    $report.Add("# What the release at $($commitId.Substring(0, 9)) can break in its consumers")
    $report.Add('')
    $report.Add('Made by C-Find-ConsumersTheReleaseMayBreak: what the release removes or changes in its packages'' public API that can break a consumer''s build, as C-Compare-PublicApi -SinceRelease compares each package with its last release, and the lines of the consumers'' tracked source files that use it, found by its simple name: its help says how. A name that other code uses too finds that code as well.')
    $report.Add('')
    $report.Add('## The release')
    $report.Add('')
    if ($released.Count -eq 0) { $report.Add('It releases no package: every package''s version at the commit was released before it.') }
    foreach ($package in $released) {
        $line = if ($package.LastRelease) { "- $($package.PackageId) $($package.Version), last released as ``$($package.LastRelease)``" } else { "- $($package.PackageId) $($package.Version), never released before: it can break nothing" }
        $report.Add($line)
    }
    $report.Add('')
    $report.Add('## The consumers')
    $report.Add('')
    foreach ($consumer in $searched) {
        $usedPackages = @($released | Where-Object { $consumersOfEachPackage[$_.PackageId] -contains $consumer } | ForEach-Object PackageId)
        $report.Add("- **$($consumer.Name)** ($($consumer.Path), at $($consumer.Head)): searched for the changes to $($usedPackages -join ', ')")
    }
    $notSearched = @($compzeConsumers | Where-Object { $searched -notcontains $_ })
    if ($notSearched.Count -gt 0) { $report.Add("- Not searched, as they reference neither the release's packages nor what depends on them: $(@($notSearched.Name) -join ', ')") }
    if ($compzeConsumers.Count -eq 0) { $report.Add('No repository searched references a Compze package.') }

    foreach ($package in $released | Where-Object LastRelease) {
        $changes = @($changesOfEachPackage[$package.PackageId])
        $report.Add('')
        $report.Add("## $($package.PackageId) $($package.Version)")
        $report.Add('')
        if ($changes.Count -eq 0) { $report.Add("Nothing that can break a consumer's build, since ``$($package.LastRelease)``."); continue }
        $consumersOfIt = @($consumersOfEachPackage[$package.PackageId])
        $searchedIn = if ($consumersOfIt.Count -gt 0) { "searched for in $(@($consumersOfIt.Name) -join ', ')" } else { 'no consumer references it, directly or through another package' }
        $report.Add("$($changes.Count) changes that can break a consumer's build, since ``$($package.LastRelease)``; $searchedIn.")

        $used = @($changes | Where-Object { $_.Uses.Count -gt 0 })
        if ($used.Count -gt 0) {
            $report.Add('')
            $report.Add('### Used by a consumer')
            $report.Add('')
            foreach ($change in $used) {
                $report.Add((ChangeLine $change))
                $report.Add("  - searched for $(SearchedFor $change); $(LineCount $change.Uses.Count):")
                $report.AddRange([string[]]@(UseLines $change.Uses '    '))
                if ($change.UsesInFilesThatDoNotSpellTheType.Count -gt 0) {
                    $report.Add("  - and ``$($change.SpelledName)`` in other files; $(LineCount $change.UsesInFilesThatDoNotSpellTheType.Count):")
                    $report.AddRange([string[]]@(UseLines $change.UsesInFilesThatDoNotSpellTheType '    '))
                }
            }
        }
        $maybeUsed = @($changes | Where-Object { $_.Uses.Count -eq 0 -and $_.UsesInFilesThatDoNotSpellTheType.Count -gt 0 })
        if ($maybeUsed.Count -gt 0) {
            $report.Add('')
            $report.Add("### Spelled only in files that don't spell its type")
            $report.Add('')
            $report.Add("More likely another type's member of the same name, unless the file reaches the type without spelling it, as through var.")
            $report.Add('')
            foreach ($change in $maybeUsed) {
                $report.Add((ChangeLine $change))
                $report.Add("  - ``$($change.SpelledName)``; $(LineCount $change.UsesInFilesThatDoNotSpellTheType.Count):")
                $report.AddRange([string[]]@(UseLines $change.UsesInFilesThatDoNotSpellTheType '    '))
            }
        }
        $unused = @($changes | Where-Object { $_.Uses.Count -eq 0 -and $_.UsesInFilesThatDoNotSpellTheType.Count -eq 0 })
        if ($unused.Count -gt 0) {
            $report.Add('')
            $report.Add('### Used by no consumer searched')
            $report.Add('')
            foreach ($change in $unused) { $report.Add((ChangeLine $change)) }
        }
    }

    if ($OutFile) { $report | Set-Content -Encoding utf8 $OutFile } else { $report }
}
