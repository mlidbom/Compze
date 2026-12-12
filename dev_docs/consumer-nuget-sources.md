# Restore from the shared Lidbom Solutions NuGet feed

Compze's packages are published to the shared feed alone: since 2026-12-12 nothing goes to nuget.org. Add this line
under `<packageSources>` in the NuGet.Config your repository and its CI use. A machine-wide or user-level source also
works for local checkouts that inherit it. A repository with `<clear />` needs the line in its own configuration.

```xml
<add key="lidbom-releases" value="https://nuget.deskmancer.com/index.json" />
```

With package source mapping, map Compze's packages to the shared feed. A more specific pattern wins over a wildcard on
another source, so `Compze.*` restores from the shared feed alone. Preserve existing patterns and substitute the actual
source keys.

```xml
<packageSourceMapping>
  <packageSource key="lidbom-releases">
    <package pattern="Compze.*" />
  </packageSource>
  <packageSource key="nuget.org">
    <package pattern="*" />
  </packageSource>
</packageSourceMapping>
```

The feed keeps every version published in the last week, each package's newest 3 versions, and every version those
depend on ([its pruning](https://github.com/mlidbom/nuget-feed#pruning)). A consumer pinned to an older version fails
its restore wherever NuGet hasn't cached it: upgrade it with `C-Upgrade-CompzePackages`. Versions published before
2026-12-10 are on nuget.org too: a consumer that must restore one the feed has pruned maps `Compze.*` to nuget.org as
well.

For an immediate upgrade, run `dotnet restore --no-http-cache` on the machine or CI runner after Create Releases
reports a successful shared-feed restore. NuGet normally caches version lists for about 30 minutes. This switch
bypasses that local HTTP cache. GitHub Pages also serves cached responses, so the workflow checks the public version
index and runs an isolated restore before announcing availability.
Trial and migration builds retain their local feed. [NuGet HTTP cache](https://learn.microsoft.com/en-us/nuget/consume-packages/managing-the-global-packages-and-cache-folders#http-cache)
