- **Breaking change. Compze now requires Compze.DependencyInjection 0.72.0-alpha.** Rebuild consumers against the new
  version. `ContainerBuilder.Build`, `MicrosoftContainerBuilder.Build` and `AutofacContainerBuilder.Build` return
  `IDependencyInjectionContainer`. Code that named `MicrosoftContainer`, `AutofacContainer` or
  `DependencyInjectionContainer`, which are internal now, names `IDependencyInjectionContainer` instead. Code that named
  `ServiceResolver` or `ScopeResolver` depends on `IServiceResolver` or `IScopeResolver`. The interfaces
  `IMicrosoftBuilderInternals`, `IMicrosoftContainerInternals`, `IAutofacBuilderInternals` and
  `IAutofacContainerInternals` are gone.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.72.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0720-alpha).
