# Restore from the shared Lidbom Solutions NuGet feed

Add this line under `<packageSources>` beside nuget.org in the NuGet.Config your repository and its CI use.
A machine-wide or user-level source also works for local checkouts that inherit it. A repository with
`<clear />` needs the line in its own configuration.

```xml
<add key="lidbom-releases" value="https://nuget.deskmancer.com/index.json" />
```

With package source mapping, add the same pattern to both sources. A more specific pattern wins over a wildcard
on another source, so an explicit `Compze.*` on only the shared feed would prevent restore once the shared feed prunes
a version, a week after nuget.org lists it.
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

For an immediate upgrade, run `dotnet restore --no-http-cache` on the machine or CI runner after Create Releases
reports a successful shared-feed restore. NuGet normally caches version lists for about 30 minutes. This switch
bypasses that local HTTP cache. GitHub Pages also serves cached responses, so the workflow checks the public version
index and runs an isolated restore before announcing availability. Nuget.org takes over after validation.
Trial and migration builds retain their local feed. [NuGet HTTP cache](https://learn.microsoft.com/en-us/nuget/consume-packages/managing-the-global-packages-and-cache-folders#http-cache)
