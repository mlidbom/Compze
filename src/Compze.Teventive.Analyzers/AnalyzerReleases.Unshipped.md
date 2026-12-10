; The rules of Compze.Teventive's analyzers that no release of Compze.Teventive has shipped yet: see AnalyzerReleases.Shipped.md.

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0009 | Design | Disabled | TeventInterfaceAnalyzer: a taggregate's tevents don't have exactly one root, which directly extends ITaggregateTevent, ITaggregateTeventWithIdentity or one other taggregate's root
CompzeTeventive0010 | Design | Disabled | TeventInterfaceAnalyzer: the root of a taggregate's tevents has no levels nested in it
CompzeTeventive0011 | Design | Disabled | TeventClassAnalyzer: a tevent class doesn't declare exactly one tevent interface
CompzeTeventive0012 | Design | Disabled | TeventClassAnalyzer: a tevent class's tevent interface doesn't extend the tevent interface of the class it derives from

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0006 | Design | Disabled | TeventClassAnalyzer: a class implements the tevents of two taggregates. Replaced by CompzeTeventive0011 and CompzeTeventive0012
CompzeTeventive0008 | Design | Disabled | TeventInterfaceAnalyzer: a tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate. Dropped
