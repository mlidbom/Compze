# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-RetiredNuGetPackageIds {
    <#
    .SYNOPSIS
    Reads RetiredNuGetPackageIds.txt — the record of package identities Compze no longer publishes under

    .DESCRIPTION
    Each recorded line names a retired package id and what replaced it. Comment lines start with '#';
    blank lines are ignored. A line that does not carry a successor is a malformed record and fails the
    read rather than being skipped: silently dropping it would silently leave a consumer on a retired package.

    .OUTPUTS
    Array of objects with PackageId, ReplacedBy and SuccessorPackageId, in file order. SuccessorPackageId is the package
    that replaced it, when one did: the package id its ReplacedBy text starts with, such as Compze.Serialization.SystemTextJson
    in "Compze.Serialization.SystemTextJson" and Compze.Serialization.Newtonsoft in "Compze.Serialization.Newtonsoft, itself
    retired since: Compze.Serialization.SystemTextJson". $null for a text that starts "none:" or "dissolved:".
    #>
    [CmdletBinding()]
    param()

    $recordPath = Join-Path $script:CompzeRoot "RetiredNuGetPackageIds.txt"
    if (-not (Test-Path $recordPath)) {
        Write-Error "Retired package record not found: $recordPath"
        return @()
    }

    $retired = @()
    $lineNumber = 0
    foreach ($line in (Get-Content $recordPath)) {
        $lineNumber++
        $trimmed = $line.Trim()
        if ($trimmed -eq '' -or $trimmed.StartsWith('#')) { continue }

        if ($trimmed -notmatch '^(?<packageId>\S+)\s*->\s*(?<replacedBy>\S.*)$') {
            Write-Error "RetiredNuGetPackageIds.txt line ${lineNumber}: expected '<package id> -> <what replaced it>' but found: $trimmed"
            return @()
        }

        $packageId = $Matches.packageId
        $replacedBy = $Matches.replacedBy.Trim()
        $retired += [PSCustomObject]@{
            PackageId          = $packageId
            ReplacedBy         = $replacedBy
            SuccessorPackageId = if ($replacedBy -match '^(?<successor>[A-Za-z0-9_]+(\.[A-Za-z0-9_]+)+)(,|$)') { $Matches.successor } else { $null }
        }
    }

    return $retired
}
