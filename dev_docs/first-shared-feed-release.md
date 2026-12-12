# First release through the shared NuGet feed

On 2026-12-02, all 29 packages in the SqlClient cancellation release restored from the shared feed **6 minutes
47 seconds after merge**. This machine confirmed that nuget.org listed and served all 29 after **1 hour 1 minute
36 seconds**. Both publishing jobs used the same release artifact. [Create Releases run](https://github.com/mlidbom/Compze/actions/runs/46974085485)

| Observation | UTC | Elapsed from merge |
|---|---|---|
| Local main fast-forwarded to `30dc1aaae` | 21:24:46 | 0 s |
| Push of main completed | 21:24:49 | 3 s |
| Existing SQL consumer restored `Compze.Sql.MicrosoftSql` 0.10.1-alpha from the shared feed | 21:31:28 | 6 min 42 s |
| SQL consumer restored with an empty packages folder and `--no-http-cache` | 21:31:29 | 6 min 43 s |
| GitHub runner observed all 29 versions in the shared feed's NuGet indexes and reached their nupkgs | 21:31:30 | 6 min 44 s |
| GitHub runner restored all 29 from the shared feed alone and verified their bytes against the original artifact | 21:31:33 | 6 min 47 s |
| This machine confirmed all 29 nuget.org registrations were listed and their nupkgs downloadable | 22:26:22 | 1 h 1 min 36 s |

The existing consumer had restored 0.10.0-alpha before the release. Both local upgrade restores recorded the shared
feed as the source, and `C-Get-CompzeUpgradeReport` identified 0.10.1-alpha as ready to push before nuget.org listed it.
Pages advertised `Cache-Control: max-age=600`. The table gives observed availability at these clients.
[Consumer configuration and cache guidance](consumer-nuget-sources.md)

The nuget.org timing includes a recovery. After uploading the first package and symbols, the job passed a malformed
prerelease argument to GitHub CLI. The retry resumed with the original artifact and drafts targeted at `30dc1aaae`.
Nuget.org accepted the last upload at 21:43:54 UTC. All 29 GitHub tags point at the release commit, and the 58 release
asset digests matched the artifact. [Draft-creation fix](https://github.com/mlidbom/Compze/commit/67578d3456521e5df2eca61610a9c0b2f06d0862)

At 22:32:03 UTC all 29 package URLs on the shared feed returned 404 and the feed inventory was empty: the release's
prune job had removed them once nuget.org listed them. Its Pages branch had one reachable commit. Two seconds later a
fresh SQL consumer restored the same version from nuget.org. Since 2026-12-05 releases don't prune: a daily workflow of
mlidbom/nuget-feed removes a version a week after nuget.org lists it. Since 2026-12-12 releases go to the shared feed
alone, and that workflow keeps the last week's versions, each package's newest 3 and what they depend on.

The hosted website step stopped after DocFX printed a color-formatted zero-warning summary. The release's publishing
script then published compze.net from a detached checkout of `30dc1aaae` on this machine, confirmed by its live
`released-commit.txt`. Subsequent website builds use DocFX's native warning exit code. The next hosted release
will exercise that fix. [Site deployment](https://github.com/mlidbom/Compze/commit/37f8ab55db44f7f115b68bfc5ca8e3bb810b20bc)
