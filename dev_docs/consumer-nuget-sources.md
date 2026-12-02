# Restore from the shared Lidbom Solutions NuGet feed

Add this line under `<packageSources>` beside nuget.org in the NuGet.Config your repository and its CI use.
A machine-wide or user-level source also works for local checkouts that inherit it. A repository with
`<clear />` needs the line in its own configuration.

```xml
<add key="lidbom-releases" value="https://nuget.lidbomsolutions.com/index.json" />
```

With package source mapping, add the same pattern to both sources. A more specific pattern wins over a wildcard
on another source, so an explicit `Compze.*` on only the shared feed would prevent restore after pruning.
Preserve existing patterns and substitute the actual source keys. For another publisher, use its package IDs.

```xml
<packageSourceMapping>
  <packageSource key="lidbom-releases">
    <package pattern="Compze.*" />
  </packageSource>
  <packageSource key="nuget.org">
    <package pattern="Compze.*" />
    <package pattern="*" />
  </packageSource>
</packageSourceMapping>
```

Once Create Releases reports the versions available from the shared feed, local builds and CI can restore and push
those references. Nuget.org takes over after validation. If a restore tried a new version before it was available,
`dotnet restore --no-http-cache` refreshes the HTTP results. Trial and migration builds retain their local feed.
