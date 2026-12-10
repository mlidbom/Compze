; The rules of Compze.Tessaging.Abstractions' analyzers that a release of Compze.Tessaging.Abstractions has shipped, by release:
; Roslyn's release tracking (https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md).
; At each release of Compze.Tessaging.Abstractions, AnalyzerReleases.Unshipped.md's rules move here, under a heading of the release's
; version without its prerelease label, such as -alpha, which Roslyn's release tracking doesn't read.

## Release 0.19.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0013 | Design | Warning | TeventInterfaceNestingAnalyzer: a tevent interface is nested in a type that is no tevent interface
CompzeTeventive0014 | Design | Warning | TeventInterfaceNestingAnalyzer: an interface that is no tevent is nested in a tevent interface
