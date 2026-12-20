# Lists each call, in the PowerShell files under -Root, that reads GitHub's API or the web without retrying when the
# server reports a server error. CodePolicies.ReadRetryOnServerErrorPolicy checks the release scripts and DevScripts.
# Writes a line for each, "<file>:<line>: <the call>", with the file's path from -Root; nothing when there is none.
#
# Of the calls of gh and of PowerShell's web cmdlets, these pass:
#   - those in InvokeGitHubRead (lib/GitHubReads.ps1) and InvokeHttpRead (lib/HttpReads.ps1), which retry reads;
#   - writes, which are never retried, since one the server failed may have been done: gh release create, upload and
#     edit, gh workflow run, gh api with a method other than GET, and a web cmdlet's request with a -Method other than Get;
#   - gh run watch, which only waits: C-Verify-ReleaseCommit reads the run through InvokeGitHubRead after each watch.
# A file PowerShell can't parse is listed too: what is in it can't be checked.

param(
    [Parameter(Mandatory)][string]$Root
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$retryFunctionByCommand = @{ 'gh' = 'InvokeGitHubRead'; 'Invoke-WebRequest' = 'InvokeHttpRead'; 'iwr' = 'InvokeHttpRead'; 'Invoke-RestMethod' = 'InvokeHttpRead'; 'irm' = 'InvokeHttpRead' }

function Get-EnclosingFunctionName($Ast) {
    for ($node = $Ast.Parent; $node; $node = $node.Parent) {
        if ($node -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $node.Name }
    }
    return $null
}

# The command's arguments as they read: a quoted word without its quotes.
function Get-CommandArguments([System.Management.Automation.Language.CommandAst]$Command) {
    @($Command.CommandElements | Select-Object -Skip 1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $_.Value } else { $_.Extent.Text }
    })
}

function Test-WriteOrWait([string]$Program, [string[]]$Words) {
    if ($Program -eq 'gh') {
        if ($Words.Count -ge 2 -and "$($Words[0]) $($Words[1])" -in 'release create', 'release upload', 'release edit', 'workflow run', 'run watch') { return $true }
        if ($Words.Count -ge 1 -and $Words[0] -eq 'api') { return Test-WebWrite $Words '--method', '-X' }
        return $false
    }
    return Test-WebWrite $Words '-Method'
}

function Test-WebWrite([string[]]$Words, [string[]]$MethodParameters) {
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
        if (-not $retryFunctionByCommand.ContainsKey($program)) { continue }
        if ((Get-EnclosingFunctionName $command) -eq $retryFunctionByCommand[$program]) { continue }
        if (Test-WriteOrWait $program (Get-CommandArguments $command)) { continue }
        "${path}:$($command.Extent.StartLineNumber): $(($command.Extent.Text -split '\r?\n' | ForEach-Object Trim) -join ' ')"
    }
}
