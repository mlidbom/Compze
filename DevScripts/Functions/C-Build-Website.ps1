# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Build-Website {
    <#
    .SYNOPSIS
    Builds the website with DocFX, and fails, listing them, when DocFX reports any warning

    .DESCRIPTION
    For checking a change to the documentation in one step.

    Builds the site in src/Websites/Website as `npm run build` does, without needing Node.js: it refreshes the
    junctions that bring the co-located _docs folders into DocFX's content (Ensure-CoLocatedDocsJunctions.ps1), then
    runs `docfx build docfx.json`, which writes the site to src/Websites/Website/_site.
    src/Documentation-CoLocation.README.md describes how the site is put together.

    A DocFX warning is a broken page: a link or a code include that leads nowhere, or a table of contents entry for a
    folder DocFX doesn't have. So a build with any warning fails, and lists the warnings.

    It doesn't compile the pages' example code (the _docs/*.cs files): the Website project does that, in C-Build.

    Sets $LASTEXITCODE to 0 on success and 1 on failure, and reports a failure as an error of its own. On success it
    writes nothing.

    .EXAMPLE
    C-Build-Website
    Builds the website, and fails if DocFX warns
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param()

    $websiteFolder = Join-Path $script:CompzeSrcRoot 'Websites\Website'

    if (-not (Get-Command docfx -ErrorAction SilentlyContinue)) {
        Write-CommandFailure -Command $PSCmdlet -Message "docfx isn't installed. Install it with: dotnet tool install -g docfx"
        return
    }

    & (Join-Path $websiteFolder 'Ensure-CoLocatedDocsJunctions.ps1')

    Push-Location $websiteFolder
    try {
        $PSNativeCommandUseErrorActionPreference = $false
        $docfxOutput = @(docfx build docfx.json --warningsAsErrors --logLevel warning 2>&1 | ForEach-Object { "$_" })
        $docfxExitCode = $LASTEXITCODE
    } finally {
        Pop-Location
    }

    if ($docfxExitCode -ne 0) {
        $docfxOutput | Write-Host
        Write-CommandFailure -Command $PSCmdlet -Message "DocFX reported a warning or error while building the website (exit $docfxExitCode)."
        return
    }

    $global:LASTEXITCODE = 0
}
