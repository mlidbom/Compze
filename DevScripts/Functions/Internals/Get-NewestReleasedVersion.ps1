function Get-NewestReleasedVersion {
    # The newest version of Compze that is released, as a semantic version: the highest a release tag, v<version>, names;
    # $null when there is none. Read from the local git tags.
    @(git -C $script:CompzeRoot tag --list 'v*' | ForEach-Object { ConvertTo-ChangelogVersion $_.Substring(1) } | Where-Object { $_ } | Sort-Object) | Select-Object -Last 1
}
