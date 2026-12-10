; The rules of Compze.Teventive's analyzers that no release of Compze.Teventive has shipped yet: see AnalyzerReleases.Shipped.md.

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
