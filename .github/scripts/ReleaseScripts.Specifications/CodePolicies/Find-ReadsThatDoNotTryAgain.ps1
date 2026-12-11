# Lists each call, in the PowerShell files under -Root, that reads GitHub's API or the web without trying again when the
# server answers with a server error: what ReadsTryAgainOnServerErrorsPolicy holds the release scripts and DevScripts to.
# Writes a line for each, "<file>:<line>: <the call>", with the file's path from -Root; nothing when there is none.
#
# Of the calls of gh and of PowerShell's web cmdlets, these pass:
#   - those in InvokeGitHubRead (lib/GitHubReads.ps1) and InvokeHttpRead (lib/HttpReads.ps1), the reads that try again;
#   - writes, which are never tried again, since one the server failed may have been done: gh release create, upload and
#     edit, gh workflow run, gh api with a method other than GET, and a web cmdlet's request with a -Method other than Get;
#   - gh run watch, which only waits: C-Verify-ReleaseCommit reads the run through InvokeGitHubRead after each watch.
# A file PowerShell can't parse is listed too: what is in it can't be checked.

param(
    [Parameter(Mandatory)][string]$Root
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$readThatTriesAgain = @{ 'gh' = 'InvokeGitHubRead'; 'Invoke-WebRequest' = 'InvokeHttpRead'; 'iwr' = 'InvokeHttpRead'; 'Invoke-RestMethod' = 'InvokeHttpRead'; 'irm' = 'InvokeHttpRead' }

function NameOfTheFunctionAround($Ast) {
    for ($node = $Ast.Parent; $node; $node = $node.Parent) {
        if ($node -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $node.Name }
    }
    return $null
}

# The command's arguments as they read: a quoted word without its quotes.
function WordsOf([System.Management.Automation.Language.CommandAst]$Command) {
    @($Command.CommandElements | Select-Object -Skip 1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $_.Value } else { $_.Extent.Text }
    })
}

function IsAWriteOrAWait([string]$Program, [string[]]$Words) {
    if ($Program -eq 'gh') {
        if ($Words.Count -ge 2 -and "$($Words[0]) $($Words[1])" -in 'release create', 'release upload', 'release edit', 'workflow run', 'run watch') { return $true }
        if ($Words.Count -ge 1 -and $Words[0] -eq 'api') { return IsAWebWrite $Words '--method', '-X' }
        return $false
    }
    return IsAWebWrite $Words '-Method'
}

function IsAWebWrite([string[]]$Words, [string[]]$MethodParameters) {
    for ($index = 0; $index -lt $Words.Count - 1; $index++) {
        if ($Words[$index] -in $MethodParameters) { return $Words[$index + 1] -ne 'GET' }
    }
    return $false
}

foreach ($file in Get-ChildItem -LiteralPath $Root -Recurse -File -Include '*.ps1', '*.psm1' | Sort-Object FullName) {
    $path = [IO.Path]::GetRelativePath($Root, $file.FullName).Replace([IO.Path]::DirectorySeparatorChar, '/')
    $tokens = $null
    $parseErrors = $null
    $script = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$parseErrors)
    if ($parseErrors.Count -gt 0) {
        "${path}:$($parseErrors[0].Extent.StartLineNumber): PowerShell can't parse it: $($parseErrors[0].Message)"
        continue
    }
    $commands = $script.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true)
    foreach ($command in $commands) {
        $program = $command.GetCommandName()
        if (-not $program) { continue }
        $program = $program -replace '\.exe$', ''
        if (-not $readThatTriesAgain.ContainsKey($program)) { continue }
        if ((NameOfTheFunctionAround $command) -eq $readThatTriesAgain[$program]) { continue }
        if (IsAWriteOrAWait $program (WordsOf $command)) { continue }
        "${path}:$($command.Extent.StartLineNumber): $(($command.Extent.Text -split '\r?\n' | ForEach-Object Trim) -join ' ')"
    }
}
