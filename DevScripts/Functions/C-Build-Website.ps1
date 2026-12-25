function C-Build-Website {
    <#
    .SYNOPSIS
    Builds compze.net with this checkout's pages, and fails, listing them, on broken links in them

    .DESCRIPTION
    For checking a change to this repository's pages, the _docs folders, before it is published. Takes them as they are
    in the checkout, uncommitted changes included, and the rest of the site as it is published.

    The scripts of mlidbom/Compze.Website do the work, from a clone of its main made for the occasion. A broken link in another
    repository's pages, such as one to a heading that this checkout renames, is a warning: tell that repository's head of it.

    It doesn't compile the pages' example code: the project Compze.Tests.DocumentationExamples does that, in C-Build.

    .PARAMETER Serve
    Serves the built site at http://localhost:8080 until it is stopped with Ctrl+C.

    .EXAMPLE
    C-Build-Website
    Checks the pages

    .EXAMPLE
    C-Build-Website -Serve
    Checks the pages, and shows the site with them in it
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param([switch]$Serve)

    $website = Join-Path ([IO.Path]::GetTempPath()) "Compze.Website-$([guid]::NewGuid())"
    try {
        $PSNativeCommandUseErrorActionPreference = $false
        git clone --quiet --depth 1 https://github.com/mlidbom/Compze.Website $website
        if ($LASTEXITCODE -ne 0) { Write-CommandFailure -Command $PSCmdlet -Message "Couldn't clone mlidbom/Compze.Website, whose scripts build the site."; return }

        & (Join-Path $website scripts Build-Site.ps1) -PagesOf $script:CompzeRoot -Serve:$Serve
        $global:LASTEXITCODE = 0
    } catch {
        Write-CommandFailure -Command $PSCmdlet -Message $_.Exception.Message
    } finally {
        if (Test-Path $website) { Remove-Item -Recurse -Force $website }
    }
}
