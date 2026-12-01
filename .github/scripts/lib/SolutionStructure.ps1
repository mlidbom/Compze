# The solution structure, which C-Validate-SolutionStructure checks before each C-Build, and the build-and-test action
# before each CI build (Assert-SolutionStructure.ps1):
#
# - Every solution file at the root of the repository names only project files that exist. A solution that names a
#   project that is gone fails to restore, and nothing else notices: Compze.Threading.slnx went on naming
#   Compze.Internals.Threading for eight months after the project was dissolved, in March 2026.
# - Every project under src/ and test/ has the flat layout: src/<ProjectName>/<ProjectName>.csproj, or the same under
#   test/. The build's own scaffolding is exempt: the website, the solution-structure projects and the msbuild tasks.
#
# The project files are those git knows of: tracked, or untracked and not ignored. A walk of the folders would descend
# into every build's output too, which takes over a second in a built checkout.
#
# The functions read the clone of the repository that this file is in. DevScripts dot-sources this file into an
# interactive PowerShell session, so nothing in it may call exit.

$RepositoryRoot = git -C $PSScriptRoot rev-parse --show-toplevel

# Folders whose projects are the build's own scaffolding rather than Compze's projects, so the flat layout doesn't apply.
$FoldersExemptFromTheFlatLayout = @(
    'src/Websites/'          # The website, with DocFX's folders around it.
    'src/SolutionStructure/' # The projects that show the repository's other files in the IDE.
    'src/msbuild/'           # The build's MSBuild files, shown in the IDE.
)

function GetSolutionStructureViolations {
    # Each violation, as a sentence that says what is wrong and where.
    GetProjectFilesNamedBySolutionsThatDoNotExist
    GetProjectFilesOutsideTheFlatLayout
}

function GetProjectFilesNamedBySolutionsThatDoNotExist {
    $solutions = @(Get-ChildItem -LiteralPath $RepositoryRoot -Filter '*.slnx' -File)
    if ($solutions.Count -eq 0) { throw "Found no solution file in $RepositoryRoot, so the check would pass having checked nothing." }

    foreach ($solution in $solutions) {
        foreach ($project in ([xml](Get-Content -Raw -LiteralPath $solution.FullName)).SelectNodes('//Project')) {
            $projectFile = $project.GetAttribute('Path').Replace('\', '/')
            if (-not (Test-Path -LiteralPath (Join-Path $RepositoryRoot $projectFile) -PathType Leaf)) {
                "$($solution.Name) names $projectFile, which doesn't exist."
            }
        }
    }
}

function GetProjectFilesOutsideTheFlatLayout {
    $projectFiles = @(git -C $RepositoryRoot ls-files --cached --others --exclude-standard -- 'src/*.csproj' 'test/*.csproj')
    if ($LASTEXITCODE -ne 0) { throw "git couldn't list the project files of $RepositoryRoot." }
    if ($projectFiles.Count -eq 0) { throw "git listed no project files under src/ and test/ of $RepositoryRoot, so the check would pass having checked nothing." }

    foreach ($projectFile in $projectFiles) {
        if (@($FoldersExemptFromTheFlatLayout | Where-Object { $projectFile.StartsWith($_, [StringComparison]::Ordinal) }).Count -gt 0) { continue }

        $segments = $projectFile.Split('/')
        $projectName = [System.IO.Path]::GetFileNameWithoutExtension($projectFile)
        $whereTheFlatLayoutPutsIt = "$($segments[0])/$projectName/$projectName.csproj"
        if ($projectFile -cne $whereTheFlatLayoutPutsIt) {
            "$projectFile should be $whereTheFlatLayoutPutsIt`: each project has a folder of its own, named as the project is, directly under src/ or test/."
        }
    }
}
