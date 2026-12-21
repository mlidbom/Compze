# Restore from the shared Lidbom Solutions NuGet feed

Add this line under `<packageSources>` beside nuget.org in the NuGet.Config your repository and its CI use.
A machine-wide or user-level source also works for local checkouts that inherit it. A repository with
`<clear />` needs the line in its own configuration.

```xml
<add key="lidbom-releases" value="https://nuget.deskmancer.com/index.json" />
```

A repository with central package management and more than one feed gets the warning NU1507 (map your package sources)
until it has a package source mapping. Look for every package on both feeds:

```xml
<packageSourceMapping>
  <packageSource key="lidbom-releases">
    <package pattern="*" />
  </packageSource>
  <packageSource key="nuget.org">
    <package pattern="*" />
  </packageSource>
</packageSourceMapping>
```

Then every package on the shared feed is found, whatever its name (Magnus, 2026-12-21, on
[Why filter what we use from our nuget feed?](cloyt:topic?id=6a86d274f2cb4cf68ed46e45561c4dfd)).

A mapping that keeps narrower patterns needs the same ones on both feeds. A more specific pattern wins over a wildcard on
another source, so `Compze.*` on only the shared feed would prevent restore once the shared feed prunes a version.
It retains every version of the last week, each package's newest 3 and what those depend on
([its pruning](https://github.com/mlidbom/nuget-feed#pruning)), whether nuget.org has them or not: since 2026-12-10,
while nuget.org has locked the account, a pruned version is on neither feed.

For an immediate upgrade, run `dotnet restore --no-http-cache` on the machine or CI runner after Create Releases
reports a successful shared-feed restore. NuGet normally caches version lists for about 30 minutes. This switch
bypasses that local HTTP cache. GitHub Pages also serves cached responses, so the workflow checks the public version
index and runs an isolated restore before announcing availability. Nuget.org serves the release too after validation.
Trial and migration builds retain their local feed. [NuGet HTTP cache](https://learn.microsoft.com/en-us/nuget/consume-packages/managing-the-global-packages-and-cache-folders#http-cache)
