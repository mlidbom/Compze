- **This package no longer brings in Compze.Contracts.** If your code uses Compze.Contracts and got it only through this package,
  reference Compze.Contracts 0.8.0 yourself, or move your code to Compze.Internals.Contracts, whose
  [changelog](https://github.com/mlidbom/Compze.Utilities/blob/main/src/Compze.Internals.Contracts/CHANGELOG.md) says how. The two work
  side by side.
- **The assertion exceptions that Compze.Threading and Compze.DependencyInjection throw change type,** as those of Compze's own
  packages did in 0.114.0-alpha. Code that names the old `StateAssertionFailedException` or `ArgumentAssertionFailedException`, those of
  `Compze.Contracts.Exceptions`, may still compile, but a `catch` of one catches nothing. Name `InvalidOperationException`
  for the first and `ArgumentException` for the second, from which the old and the new derive alike.
- **Requires newer versions of the packages that Compze's other repositories release.** Raise those that you pin together with
  Compze's:
  - Compze.Threading 0.33.0 (was 0.32.1)
  - Compze.DependencyInjection 0.75.0-alpha (was 0.74.0-alpha)
  - Compze.TypeIdentifiers 0.74.0-alpha (was 0.73.0-alpha)
  - Compze.TypeIdentifiers.DependencyInjection 0.71.0-alpha (was 0.70.1-alpha)
  - Compze.Tessaging.Abstractions 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Abstractions 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.SystemBX 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.TransactionsBX 0.81.0-alpha (was 0.80.0-alpha)
  - Compze.Internals.UnitOfWork 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.UnitOfWork 0.83.0-alpha (was 0.82.0-alpha)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and new gives
  the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Threading.Interprocess 0.34.0-alpha, which requires exactly Compze.Threading 0.33.0
  - Compze.Tessaging and the packages released with it, all at 0.117.0-alpha: Compze.Tessaging.MicrosoftSql,
    Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
    Compze.Hosting.Testing
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.75.0-alpha, which require exactly
    Compze.DependencyInjection 0.75.0-alpha
