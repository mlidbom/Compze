# Restore from the shared Lidbom Solutions NuGet feed

Add this line under `<packageSources>` beside nuget.org in the NuGet.Config your repository and its CI use.
A machine-wide or user-level source also works for local checkouts that inherit it. A repository with
`<clear />` needs the line in its own configuration.

```xml
<add key="lidbom-releases" value="https://nuget.deskmancer.com/index.json" />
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

For an immediate upgrade, run `dotnet restore --no-http-cache` on the machine or CI runner after Create Releases
reports a successful shared-feed restore. NuGet normally caches version lists for about 30 minutes. This switch
bypasses that local HTTP cache. GitHub Pages also serves cached responses, so the workflow checks the public version
index and runs an isolated restore before announcing availability. Nuget.org takes over after validation.
Trial and migration builds retain their local feed. [NuGet HTTP cache](https://learn.microsoft.com/en-us/nuget/consume-packages/managing-the-global-packages-and-cache-folders#http-cache)

## When nuget.deskmancer.com is down

A restore that has to ask the feeds fails with NU1301 while the shared feed can't be reached. NuGet doesn't fall back
to nuget.org for a source it can't reach. deskmancer-owner-rep found it on 2026-12-05, in a CI run that missed its
package cache. A restore that finds every version it needs in the NuGet global packages folder succeeds, so a machine
or a CI cache that already holds them restores as usual, with only NuGet's vulnerability audit warning that it couldn't
read the feed (NU1900). With package source mapping, only the `Compze.*` packages are asked of the shared
feed, but a solution that uses Compze restores some.

During an outage, restore with `dotnet restore --ignore-failed-sources`, or pass `-p:RestoreIgnoreFailedSources=true`
to a build or test that restores. NuGet then warns about the feed it can't reach (NU1801) and restores from nuget.org.
A version only the shared feed has, one nuget.org hasn't served yet, still fails, with NU1102, until either feed
serves it. Waiting for the feed to come back and rerunning the CI run is the other way.

Use the switch for the outage, not for good. Left on while nuget.org is down, it would let NuGet take a newer version
from the shared feed in place of a version it can't find, with no more than a warning (NU1603).
[NU1301](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu1301) ·
[NU1801](https://learn.microsoft.com/en-us/nuget/reference/errors-and-warnings/nu1801) ·
[RestoreIgnoreFailedSources](https://learn.microsoft.com/en-us/nuget/reference/msbuild-targets#restore-properties)
