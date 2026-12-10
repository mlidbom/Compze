; The rules of Compze.Teventive's analyzers that a release of Compze.Teventive has shipped, by release: Roslyn's release tracking
; (https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md).
; At each release of Compze.Teventive, AnalyzerReleases.Unshipped.md's rules move here, under a heading of the release's version
; without its prerelease label, such as -alpha, which Roslyn's release tracking doesn't read: 0.21.0 is Compze.Teventive 0.21.0-alpha.

## Release 0.21.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0001 | Design | Warning | TeventInterfaceAnalyzer: a tevent interface extends a level of a taggregate's tevent hierarchy from outside it
CompzeTeventive0002 | Design | Warning | TeventInterfaceAnalyzer: a type nested in a level of a taggregate's tevent hierarchy is no level below it
CompzeTeventive0003 | Design | Warning | TeventInterfaceAnalyzer: a tevent interface extends the tevent hierarchy of another taggregate
CompzeTeventive0004 | Design | Warning | TeventClassAnalyzer: a class implements a taggregate's tevent without being one of that taggregate's tevent classes
CompzeTeventive0005 | Design | Warning | TeventClassAnalyzer: a tevent class is declared in another assembly than its taggregate's tevent hierarchy
CompzeTeventive0006 | Design | Warning | TeventClassAnalyzer: a class implements the tevents of two taggregates
CompzeTeventive0007 | Design | Warning | TeventPublishingAnalyzer: a taggregate's tevent is published from outside the taggregate
CompzeTeventive0008 | Design | Warning | TeventInterfaceAnalyzer: a tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate

## Release 0.22.1

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
CompzeTeventive0001 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0002 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0003 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0004 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0005 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0006 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0007 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
CompzeTeventive0008 | Design | Disabled | Design | Warning | Off by default until Magnus has signed off on the rules
