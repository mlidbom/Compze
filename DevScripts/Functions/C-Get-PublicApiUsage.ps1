# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Get-PublicApiUsage {
    <#
    .SYNOPSIS
    Lists who uses each public type and member of Compze's libraries, and what few or none use: the other Compze libraries, Compze's tests, and the repositories that use Compze's packages

    .DESCRIPTION
    Use the report to review a library's public API before a stable release. The first table shows which
    libraries and repositories use each library. The report then lists public types and members that no other
    Compze library references and that at most -MaxUsers consumer repositories use.

    Each entry distinguishes uses in the declaring library, its own specifications, other test sprojs,
    published documentation, samples and DevScripts.

    Sources of usage data
    - The public API, and what each Compze library references of the others: the compiled libraries' metadata, exact.
      It builds the solution first, unless NoBuild.
    - A repository's use: the metadata of its projects' newest builds, exact but only as current as the builds, and the
      names in the files git tracks, current, where another type's member of the same name counts too. The report marks
      a use found in source only with ~, and says how old each repository's builds are.
    - A use in Compze's own library, its tests and its documentation: the names in Compze's tracked source.

    A listed type stands for its members. A static class's members are listed instead of the class, since a call to an
    extension method doesn't name its class. Overrides, and members such as Equals and Dispose that callers reach through
    a .NET interface, aren't listed. In a library for tests, those ending in .Testing, Compze.Must and Compze.xUnit*, a
    use by one of Compze's test projects counts, other than the library's own specifications.

    The work is done by Internals/PublicApiUsage.cs, run with dotnet run --file.

    .PARAMETER Repositories
    The repositories to search for uses. Defaults to the git repositories beside Compze's main checkout, leaving out
    worktrees, which would count a repository twice: those whose tracked project files reference a Compze package are
    searched, and the report names the others.

    .PARAMETER MaxUsers
    List what at most this many of the repositories use. Defaults to 1: what one repository uses, or none.

    .PARAMETER Projects
    The libraries to report on, by project name, wildcards allowed. Defaults to every library under src that is built.

    .PARAMETER NoBuild
    Use the libraries as last built.

    .PARAMETER OutFile
    Where to write the report, as Markdown. Defaults to writing it to the output.

    .PARAMETER TsvFile
    Where to write every public type and member with its users, as tab-separated values, for questions the report doesn't answer.

    .EXAMPLE
    C-Get-PublicApiUsage -OutFile $env:TEMP\public-api-usage.md

    .EXAMPLE
    C-Get-PublicApiUsage -Projects Compze.Tessaging* -MaxUsers 0 -NoBuild
    #>
    [CmdletBinding()]
    param(
        [string[]]$Repositories,
        [int]$MaxUsers = 1,
        [string[]]$Projects,
        [switch]$NoBuild,
        [string]$OutFile,
        [string]$TsvFile
    )

    if (-not $NoBuild -and -not (Invoke-BuildWithValidation)) {
        Write-Error "The build failed, so the libraries' public API can't be read."
        return
    }

    if (-not $Repositories) { $Repositories = @(Get-RepositoriesBesideCompze) }

    $arguments = @('--compze', $script:CompzeRoot, '--max-users', $MaxUsers)
    foreach ($repository in $Repositories) { $arguments += @('--repository', $repository) }
    foreach ($project in $Projects) { $arguments += @('--project', $project) }
    if ($TsvFile) { $arguments += @('--tsv', [IO.Path]::GetFullPath($TsvFile)) }

    $report = dotnet run --file (Join-Path $PSScriptRoot 'Internals/PublicApiUsage.cs') -- @arguments
    if ($LASTEXITCODE -ne 0) {
        $report | Out-Host
        Write-Error "Reading the public API's usage failed."
        return
    }

    if ($OutFile) { $report | Set-Content -LiteralPath $OutFile -Encoding utf8 }
    else { $report }
}
