# A package file's manifest (its .nuspec): its id and version, and the release notes written into it. Used by DevScripts,
# which dot-sources this file into an interactive PowerShell session, so nothing in it may call exit.

function ReadNupkgManifest([string]$NupkgPath) {
    # The id and the version of a package file, read from its manifest.
    $package = [System.IO.Compression.ZipFile]::OpenRead($NupkgPath)
    try {
        $reader = [System.IO.StreamReader]::new((GetManifestEntry $package $NupkgPath).Open())
        try { [xml]$manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally {
        $package.Dispose()
    }
    $metadata = $manifest.package.metadata
    return [PSCustomObject]@{ PackageId = $metadata.id; Version = $metadata.version }
}

function WriteReleaseNotesIntoNupkg([string]$NupkgPath, [string]$ReleaseNotes) {
    # Sets the release notes in a package file's manifest: what nuget.org's package page and NuGet clients show as what
    # the version changed. Fails when they are longer than the 35,000 characters nuget.org accepts, which would
    # otherwise fail the push.
    $nuGetOrgReleaseNotesLimit = 35000
    if ($ReleaseNotes.Length -gt $nuGetOrgReleaseNotesLimit) {
        throw "The release notes for $NupkgPath are $($ReleaseNotes.Length) characters long, and nuget.org accepts at most $nuGetOrgReleaseNotesLimit."
    }

    $package = [System.IO.Compression.ZipFile]::Open($NupkgPath, [System.IO.Compression.ZipArchiveMode]::Update)
    try {
        $manifestStream = (GetManifestEntry $package $NupkgPath).Open()
        try {
            $manifest = [xml]::new()
            $manifest.PreserveWhitespace = $true
            $manifest.Load($manifestStream)
            SetReleaseNotesElement $manifest $ReleaseNotes

            $manifestStream.Position = 0
            $manifestStream.SetLength(0)
            $writerSettings = [System.Xml.XmlWriterSettings]::new()
            $writerSettings.Encoding = [System.Text.UTF8Encoding]::new($false)
            $writer = [System.Xml.XmlWriter]::Create($manifestStream, $writerSettings)
            try { $manifest.Save($writer) } finally { $writer.Dispose() }
        } finally {
            $manifestStream.Dispose()
        }
    } finally {
        $package.Dispose()
    }
}

function GetManifestEntry([System.IO.Compression.ZipArchive]$Package, [string]$NupkgPath) {
    # The manifest is the one .nuspec at the package root.
    $manifestEntry = $Package.Entries | Where-Object { $_.FullName -notmatch '/' -and $_.Name -like '*.nuspec' } | Select-Object -First 1
    if (-not $manifestEntry) { throw "$NupkgPath contains no .nuspec at its root, so it is not a NuGet package." }
    return $manifestEntry
}

function SetReleaseNotesElement([xml]$Manifest, [string]$ReleaseNotes) {
    $metadata = $Manifest.SelectSingleNode("/*[local-name()='package']/*[local-name()='metadata']")
    $releaseNotesElement = $metadata.SelectSingleNode("*[local-name()='releaseNotes']")
    if (-not $releaseNotesElement) {
        # Placed after the description, where the .NET SDK's pack places it, and indented like its siblings.
        $description = $metadata.SelectSingleNode("*[local-name()='description']")
        $releaseNotesElement = $Manifest.CreateElement('releaseNotes', $metadata.NamespaceURI)
        $metadata.InsertAfter($releaseNotesElement, $description) | Out-Null
        $metadata.InsertAfter($Manifest.CreateWhitespace($description.PreviousSibling.Value), $description) | Out-Null
    }
    $releaseNotesElement.InnerText = $ReleaseNotes
}
