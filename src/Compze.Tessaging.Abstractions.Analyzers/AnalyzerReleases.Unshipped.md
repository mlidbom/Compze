; The rules of Compze.Tessaging.Abstractions' analyzers that no release of Compze.Tessaging.Abstractions has shipped yet: see
; AnalyzerReleases.Shipped.md.

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CompzeTeventive0001 | Design | Disabled | TeventInterfaceAnalyzer: a tevent interface other than its hierarchy's root is not nested in the root
CompzeTeventive0002 | Design | Disabled | TeventInterfaceAnalyzer: a tevent interface nested in a tevent interface doesn't implement it
CompzeTeventive0003 | Design | Disabled | TeventInterfaceAnalyzer: a tevent interface extends a tevent interface of a hierarchy its own neither is nor inherits
CompzeTeventive0009 | Design | Disabled | TeventInterfaceAnalyzer: a tevent hierarchy doesn't have exactly one root
CompzeTeventive0010 | Design | Disabled | TeventInterfaceAnalyzer: the root of a tevent hierarchy has no levels nested in it
CompzeTeventive0011 | Design | Disabled | TeventClassAnalyzer: a tevent class doesn't declare exactly one tevent interface
CompzeTeventive0012 | Design | Disabled | TeventClassAnalyzer: a tevent class's tevent interface doesn't extend the tevent interface of the class it derives from
CompzeTeventive0013 | Design | Disabled | TeventInterfaceNestingAnalyzer: a tevent interface is nested in a type that is no tevent interface
CompzeTeventive0014 | Design | Disabled | TeventInterfaceNestingAnalyzer: an interface that is no tevent is nested in a tevent interface
