# Compze's frameworks keep their public surface minimal; its utility libraries may offer more

Teventive, Tessaging, the tevent store and Compze's other frameworks are complex, and change how systems can be built.
For them, a smaller surface is better: Compze builds the hard parts, and exposes them so that consumers can easily build
the easy parts themselves, unhindered by Compze. Their interfaces stay minimal, and stay C# interfaces, so that anything
behind them can change: a consumer doesn't know the implementing types.

A public member is hard to remove once consumers use it. The bulk reader once sorted its result, before we found that
sorting at every call could cost more than what consumers did with it. Had thousands of consumers relied on that order,
removing it would have broken them all. So a framework omits conveniences that consumers can build themselves.

Compze.SystemBX and Compze.Internals.SystemBX are deliberately the opposite: small conveniences, such as the `*Ordinal`
string methods, with almost no dependencies between them, which cost next to nothing to maintain and are unlikely to
surprise anyone. A more readable convenience than the BCL's is welcome there. Compze.SystemBX, in Compze.Utilities,
contains those designed for every consumer, with an API kept stable. Compze.Internals.SystemBX, Compze's catch-all, in
Compze.Infrastructure since 2026-12-24, contains the rest, and may change in any release (Magnus, 2026-12-10). See
[Compze has only what improves on the BCL](001-compze-has-only-what-improves-on-the-bcl.md).
