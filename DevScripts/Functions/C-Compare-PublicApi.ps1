# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Compare-PublicApi {
    <#
    .SYNOPSIS
    Lists the public API changes between two commits, project by project: every public and protected type and member added, removed or changed

    .DESCRIPTION
    What a branch changes in what code outside the repository can compile against: for a review of a branch's public
    API, and for a release's changelog. With SinceRelease, what a release changes: each package compared with its last
    release.

    It builds the changed projects on both sides, with the MSBuild nodes and priority C-Build builds with, has DocFX's metadata step
    (the one that generates the website's API pages) describe each one's public API as a declaration per type and member,
    and compares the declarations. A side
    that is a commit rather than the working tree is checked out in a temporary worktree, which is removed afterwards.

    A type or member whose declaration changed, such as a constraint, a base type or a modifier, is listed as changed. A
    method whose parameter types changed is a different method, so it's listed as one removed and one added, unless the
    only change is a paired type's new name (below). Doc comments are not compared.

    A type that moved to another namespace or project, or was renamed, is listed once, as moved or renamed, with the
    changes to its declaration and members, when evidence pairs it with what it was. The report says, for each pairing,
    what it rests on. The evidence, tried again for as long as it pairs more:
    - The same full name, in another project.
    - Its file. A pair of files is a file git sees renamed (git diff -M, at git's default of 50% similar), a file with the
      same path on both sides, or the files that declare two types already paired. In a pair of files, the types of the
      same name pair, and then the one type left unpaired on each side, if there is one.
    - Its namespace's move. A project's rename (its project file renamed, as git sees it) moves the namespaces under the
      project's name, and a type already paired moves its own namespace. A type then pairs with the type of the same name
      in the namespace it moved to, or of its name renamed as the namespace was: the move from
      Compze.Teventive.StateStore to Compze.Teventive.MemoryImageStateStore pairs IStateStore with IMemoryImageStateStore.
    A type that the evidence would pair with two others is paired with neither. Pairing happens only among the projects
    compared, so a renamed project's old and new names must both be among them, as they are by default. The paired types'
    new names are then used on the base side too, so that a member is compared with its counterpart, and a declaration
    that only names a paired type is not listed as changed. A type that nothing pairs is listed as removed, and what
    replaced it as added.

    DocFX doesn't see everything, and the report says what it misses: it skips the members of C# 14 extension blocks, so
    the report names the changed files that hold such blocks, to compare with git diff, or, with
    IncludeExtensionBlockMembers, compares them too. It doesn't list the constructor C# gives a class that declares none,
    so the command adds it, marked "(implicit)".

    The work is done by Internals/Get-PublicApiComparison.ps1, which C-Find-ConsumersTheReleaseMayBreak reads the changes
    from too.

    .PARAMETER Base
    What to compare against. The merge-base of it and Head is used, as git diff Base...Head does. Defaults to main.

    .PARAMETER SinceRelease
    Compare each package with its last release before Head instead of with Base: the most recently created of its release
    tags, <PackageId>/v<Version>, that Head's history holds, other than one of Head itself, which is the release Head
    makes. A package never released is compared with nothing, so all of its public API is added.

    .PARAMETER Head
    The commit to compare. Defaults to the working tree, uncommitted changes included.

    .PARAMETER Projects
    The projects to compare, by name, wildcards allowed. Defaults to the Compze projects under src with changed files; with
    SinceRelease, to the packages whose files changed since their last release, and those never released.

    .PARAMETER IncludeExtensionBlockMembers
    Compare the members of C# 14 extension blocks too, which DocFX skips: they are read from the built assemblies, and listed
    under the static class that declares them, declared as extension(<receiver>) <member>, without their nullable
    annotations and constraints.

    .PARAMETER OutFile
    Where to write the report, as markdown. Defaults to writing it to the output.

    .EXAMPLE
    C-Compare-PublicApi

    .EXAMPLE
    C-Compare-PublicApi -Base main -Head my-branch -OutFile $env:TEMP\public-api-changes.md

    .EXAMPLE
    C-Compare-PublicApi -SinceRelease -Head HEAD

    What the release prepared at HEAD changes in the public API of each package it releases.
    #>
    [CmdletBinding(DefaultParameterSetName = 'AgainstBase')]
    param(
        [Parameter(ParameterSetName = 'AgainstBase')]
        [string]$Base = "main",
        [Parameter(ParameterSetName = 'SinceRelease', Mandatory = $true)]
        [switch]$SinceRelease,
        [string]$Head,
        [string[]]$Projects,
        [switch]$IncludeExtensionBlockMembers,
        [string]$OutFile
    )

    $ErrorActionPreference = 'Stop'

    function TypeChangeLines($changes) {
        if ($changes.Declaration) {
            "- changed: ``$($changes.Declaration.Before.Declaration)``"
            "  to: ``$($changes.Declaration.Now.Declaration)``"
        }
        foreach ($member in $changes.Members) {
            switch ($member.Change) {
                'removed' { "- removed: ``$($member.Before.Declaration)``" }
                'changed' { "- changed: ``$($member.Before.Declaration)``"; "  to: ``$($member.Now.Declaration)``" }
                'added' { "- added: ``$($member.Now.Declaration)``" }
            }
        }
    }

    function Report($comparison) {
        $report = [System.Collections.Generic.List[string]]::new()
        $report.Add("# Public API changes: $($comparison.Description)")
        $report.Add('')
        $source = if ($IncludeExtensionBlockMembers) { ', and, for the members of C# 14 extension blocks, which DocFX skips, from the built assemblies' } else { '' }
        $report.Add("Made by C-Compare-PublicApi, from the declarations DocFX's metadata step gives each public and protected type and member$source. A method whose parameter types changed is listed as one removed and one added, unless the only change is a paired type's new name. A type that moved to another namespace or project, or was renamed, is listed as moved or renamed, under the project it's in now, with the evidence that pairs it with what it was. A type that nothing pairs is listed as removed, and what replaced it as added.")
        if ($comparison.FilesWithExtensionBlocks.Count -gt 0) {
            $report.Add('')
            $report.Add('**Not in this report: the members of C# 14 extension blocks.** DocFX skips them (its pull request 10943 made it skip them rather than fail), so compare them with git diff. These changed files hold extension blocks:')
            $report.Add('')
            foreach ($file in $comparison.FilesWithExtensionBlocks) { $report.Add("- ``$file``") }
        }
        if ($comparison.Releases.Count -gt 0) {
            $report.Add('')
            $report.Add('Each package is compared with its last release:')
            $report.Add('')
            foreach ($release in $comparison.Releases.GetEnumerator()) {
                $report.Add($(if ($release.Value) { "- $($release.Key): ``$($release.Value)``" } else { "- $($release.Key): never released, so all of its public API is added" }))
            }
        }

        foreach ($project in $comparison.Projects) {
            $report.Add('')
            $report.Add("## $($project.Project)")
            $report.Add('')
            $movedHere = if ($project.Moves.Count -gt 0) { ", $($project.Moves.Count) moved or renamed" } else { '' }
            $counts = $project.Counts
            $report.Add("$($project.AddedTypes.Count) types added, $($project.RemovedTypes.Count) removed, $($counts.ChangedTypes) changed$movedHere; in the types on both sides, $($counts.AddedMembers) members added, $($counts.RemovedMembers) removed, $($counts.ChangedMembers) changed.")
            if ($project.ProjectsMovedTo.Count -gt 0) {
                $otherProjects = @($project.ProjectsMovedTo | Sort-Object -Unique)
                $where = if ($otherProjects.Count -eq 1) { 'another project, and are listed under it' } else { 'other projects, and are listed under them' }
                $report.Add('')
                $report.Add("$($project.ProjectsMovedTo.Count) of its types moved to $($where): $($otherProjects -join ', ').")
            }
            if ($project.AddedTypes.Count -gt 0) {
                $report.Add(''); $report.Add('### Added types')
                foreach ($added in $project.AddedTypes) {
                    $report.Add(''); $report.Add("- ``$($added.Type.FullName)``: ``$($added.Type.Declaration)``")
                    foreach ($member in $added.Members) { $report.Add("  - ``$($member.Declaration)``") }
                }
            }
            if ($project.RemovedTypes.Count -gt 0) {
                $report.Add(''); $report.Add('### Removed types'); $report.Add('')
                foreach ($type in $project.RemovedTypes) { $report.Add("- ``$($type.FullName)``: ``$($type.Declaration)``") }
            }
            if ($project.Moves.Count -gt 0) {
                $report.Add(''); $report.Add('### Moved and renamed types')
                foreach ($move in $project.Moves) {
                    $lines = @(TypeChangeLines $move.Changes)
                    $fromProject = if ($move.Base.Assembly -ne $project.Project) { "From the project $($move.Base.Assembly). " } else { '' }
                    $nothingElse = if ($lines.Count -eq 0) { ' Nothing else changed.' } else { '' }
                    $report.Add('')
                    $report.Add("#### ``$($move.Base.FullName)`` to ``$($move.Head.FullName)``")
                    $report.Add('')
                    $report.Add("$($fromProject)Paired by $($move.Evidence).$nothingElse")
                    if ($lines.Count -gt 0) { $report.Add(''); $report.AddRange([string[]]$lines) }
                }
            }
            if ($project.ChangedTypes.Count -gt 0) {
                $report.Add(''); $report.Add('### Changed types')
                foreach ($changed in $project.ChangedTypes) {
                    $report.Add('')
                    $report.Add("#### ``$($changed.Type.FullName)``")
                    $report.Add('')
                    $report.AddRange([string[]]@(TypeChangeLines $changed.Changes))
                }
            }
        }
        if ($comparison.Unchanged.Count -gt 0) {
            $report.Add('')
            $report.Add("## No public API change")
            $report.Add('')
            $report.Add("Changed files, but not their public API: $($comparison.Unchanged -join ', ').")
        }
        $report
    }

    $comparisonArguments = @{ Head = $Head; Projects = $Projects; IncludeExtensionBlockMembers = $IncludeExtensionBlockMembers }
    if ($SinceRelease) { $comparisonArguments.SinceRelease = $true } else { $comparisonArguments.Base = $Base }
    $comparison = Get-PublicApiComparison @comparisonArguments
    if ($comparison.Projects.Count + $comparison.Unchanged.Count -eq 0) {
        $headDescription = if ($Head) { $Head } else { 'the working tree' }
        if ($SinceRelease) { Write-Output "No Compze package under src changed since its last release, at $headDescription." }
        else { Write-Output "No Compze project under src changed between $Base and $headDescription." }
        return
    }

    $report = Report $comparison
    if ($OutFile) { $report | Set-Content -Encoding utf8 $OutFile } else { $report }
}
