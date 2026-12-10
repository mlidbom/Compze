; The rules of Compze.TypeIdentifiers' analyzer that a release of Compze.TypeIdentifiers has shipped, by release: Roslyn's release
; tracking (https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md).
; At each release of Compze.TypeIdentifiers, AnalyzerReleases.Unshipped.md's rules move here, under a heading of the release's version
; without its prerelease label, such as -alpha, which Roslyn's release tracking doesn't read: 0.12.0 is Compze.TypeIdentifiers 0.12.0-alpha.

## Release 0.12.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTypeIdentifiers0001 | Design | Warning | TypeIdAnalyzer: a type that can be a value has no type id, in an assembly whose type mapper maps every such type
CompzeTypeIdentifiers0002 | Design | Warning | TypeIdAnalyzer: the analyzer can't tell which types the type mapper maps
