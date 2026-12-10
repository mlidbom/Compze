; The rules of Compze.Teventive's analyzers that no release of Compze.Teventive has shipped yet: see AnalyzerReleases.Shipped.md.

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0001 | Design | Disabled | Moved to Compze.Tessaging.Abstractions' analyzers, for every tevent
CompzeTeventive0002 | Design | Disabled | Moved to Compze.Tessaging.Abstractions' analyzers, for every tevent
CompzeTeventive0003 | Design | Disabled | Moved to Compze.Tessaging.Abstractions' analyzers, for every tevent
CompzeTeventive0006 | Design | Disabled | TeventClassAnalyzer: a class implements the tevents of two taggregates. Replaced by CompzeTeventive0011 and CompzeTeventive0012, in Compze.Tessaging.Abstractions' analyzers
CompzeTeventive0008 | Design | Disabled | TeventInterfaceAnalyzer: a tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate. Dropped
