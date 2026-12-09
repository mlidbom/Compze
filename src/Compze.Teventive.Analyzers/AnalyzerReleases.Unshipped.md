; The rules of Compze.Teventive's analyzers that no release of Compze.Teventive has shipped yet: see AnalyzerReleases.Shipped.md.

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0001 | Design | Warning | TeventInterfaceAnalyzer: a tevent interface extends a level of a taggregate's tevent hierarchy from outside it
CompzeTeventive0002 | Design | Warning | TeventInterfaceAnalyzer: an interface nested in a level of a taggregate's tevent hierarchy doesn't extend that level
CompzeTeventive0003 | Design | Warning | TeventInterfaceAnalyzer: a tevent interface extends the tevent hierarchy of another taggregate
CompzeTeventive0004 | Design | Warning | TeventClassAnalyzer: a class implements a taggregate's tevent without being one of that taggregate's tevent classes
CompzeTeventive0005 | Design | Warning | TeventClassAnalyzer: a tevent class is declared in another assembly than its taggregate's tevent hierarchy
CompzeTeventive0006 | Design | Warning | TeventClassAnalyzer: a class implements the tevents of two taggregates
CompzeTeventive0007 | Design | Warning | TeventPublishingAnalyzer: a taggregate's tevent is published from outside the taggregate
CompzeTeventive0008 | Design | Warning | TeventInterfaceAnalyzer: a tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate
