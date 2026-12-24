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

## Release 0.23.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0009 | Design | Warning | TeventInterfaceAnalyzer: a taggregate's tevents don't have exactly one root, which directly extends ITaggregateTevent, ITaggregateTeventWithIdentity or one other taggregate's root
CompzeTeventive0010 | Design | Warning | TeventInterfaceAnalyzer: the root of a taggregate's tevents has no levels nested in it
CompzeTeventive0011 | Design | Warning | TeventClassAnalyzer: a tevent class doesn't declare exactly one tevent interface
CompzeTeventive0012 | Design | Warning | TeventClassAnalyzer: a tevent class's tevent interface doesn't extend the tevent interface of the class it derives from

### Changed Rules

Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
--------|--------------|--------------|--------------|--------------|-------
CompzeTeventive0001 | Design | Warning | Design | Disabled | On by default: Magnus signed off on the rules (2026-12-10)
CompzeTeventive0002 | Design | Warning | Design | Disabled | On by default: Magnus signed off on the rules (2026-12-10)
CompzeTeventive0003 | Design | Warning | Design | Disabled | On by default: Magnus signed off on the rules (2026-12-10)
CompzeTeventive0004 | Design | Warning | Design | Disabled | On by default: Magnus signed off on the rules (2026-12-10)
CompzeTeventive0005 | Design | Warning | Design | Disabled | On by default: Magnus signed off on the rules (2026-12-10)
CompzeTeventive0007 | Design | Warning | Design | Disabled | On by default: Magnus signed off on the rules (2026-12-10)

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0006 | Design | Disabled | TeventClassAnalyzer: a class implements the tevents of two taggregates. Replaced by CompzeTeventive0011 and CompzeTeventive0012
CompzeTeventive0008 | Design | Disabled | TeventInterfaceAnalyzer: a tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate. Dropped

## Release 0.27.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0015 | Design | Warning | TeventClassCoverageAnalyzer: a taggregate's tevent interface has no tevent class
CompzeTeventive0016 | Design | Warning | TeventPropertyAnalyzer: a tevent class's property is not read back when a stored or sent tevent is read

## Release 0.31.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0017 | Design | Warning | TeventReferenceAnalyzer: a nested tevent interface is referred to without its whole nesting

## Release 0.109.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0018 | Design | Warning | TeventSampleAnalyzer: a taggregate's tevent is sampled without its taggregate class

## Release 0.116.0

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0018 | Design | Warning | TeventSampleAnalyzer: a taggregate's tevent is sampled without its taggregate class
