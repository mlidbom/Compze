---
name: releasing-compze-packages
description: >-
  Prepare a Compze release on its work branch, verify the release commit, publish its packages at merge to the
  shared feed and nuget.org, and follow the release through compze.net. Use before preparing a release, changing
  a package version, or shipping packages to a consumer.
---

# Release each package change when its branch merges to main

Magnus gave standing approval on 2026-12-02, topic `b205074208c54f1289c06957e6bb53fe`.
The haigent prepares and verifies the release on its branch. `compze-owner-rep` reviews the exact commit and gives the go
for its fast-forward to main and release. A merge with no releasable packages publishes nothing.

No step of any release waits for nuget.org. What is published is what either public feed has, nuget.org or the shared
feed (`.github/scripts/lib/PublicFeeds.ps1`), and the preparation and the release's checks compare against that. The
next release starts once the preceding one has finished publishing: its `shared-feed` and `github-releases` jobs have
succeeded, so the shared feed serves its versions and their release tags exist. Its `nuget-org` job may still be
running, or have failed: a failed `nuget-org` is rerun on its own, and holds nothing up. Until then Create Releases
refuses to pack, and `C-Prepare-Release` and `C-SimulateRelease` refuse to run, by what the preceding release's run
shows (`.github/scripts/lib/ReleaseRunsStillPublishing.ps1`): run before then, they would take its packages for the next
release's own. So start the next release's preparation the moment the preceding one is on main: the tools stop it only
at the one step that must wait. If it stops there, run `C-Wait-ForReleaseToFinishPublishing -RunId <preceding-run-id>`
and resume preparation once it returns. Omitting `-RunId` follows the latest Create Releases run on main.

## Prepare after the last merge of main

**Run each command that builds at 4 MSBuild nodes, with node reuse off:** `C-Prepare-Release`, `C-SimulateRelease`,
`C-Pack`, `C-Compare-PublicApi` and `C-Find-ConsumersTheReleaseMayBreak` build Compze at 8 nodes unless given
`-MaxCpuCount`, a load to fit between others' work on this machine. machine-manager's terms, as they stand:

- **At 4 nodes with node reuse off, no gap is needed:**
  `$env:MSBUILDDISABLENODEREUSE = '1'; C-Prepare-Release -MaxCpuCount 4`. One such command at a time: two side by
  side, such as `C-Find-ConsumersTheReleaseMayBreak` beside `C-Compare-PublicApi`, are 8 nodes.
- **At 8, or two at once, ask machine-manager for a gap first.**
- **When machine-manager says hold or stop, do.** Its terms can change.
- **A haigent still needs its place from machine-manager before it starts:** these terms cover its commands, not its start.

`C-Verify-ReleaseCommit` runs on GitHub, and needs none of this.

First find what changed without entries: `C-Get-PackagesChangedSinceTheirRelease` lists each package
whose shipped files or shipped dependencies changed since its release tag, with whether its version is bumped and its
changelog changed, and the packages its release releases as well (below). Its shipped dependencies are what its nuspec
states, such as a version that `CompzePackagesFromOtherRepositories.props` sets, which changes no file of the package's
own (`.github/scripts/lib/ShippedDependencies.ps1`). A package that changed needs its entries before the preparation,
which takes only what changelogs gained.

- **A change that ships nothing a consumer sees** needs no release: comments only, or build settings that produce the
  same result. Check it against `git diff <release tag> HEAD -- src/<PackageId>`, then acknowledge it:
  `C-Acknowledge-UnreleasedChanges <PackageId>, ... -Reason '<why>'`. That records it in
  `.github/scripts/AcknowledgedUnreleasedChanges.txt`, to commit with the release, and it lasts until the package is
  next released. It only records: it prepares nothing. It covers changed files only: a changed dependency always
  ships, so raising a version in `CompzePackagesFromOtherRepositories.props` releases each package that ships it.
- **Otherwise `C-Prepare-Release` refuses,** changing nothing, as `C-SimulateRelease` and Create Releases do: a package
  the release leaves at its released version must not have unacknowledged changes since its release tag. The refusal
  names each package with its changed files and dependencies.

`C-Prepare-Release` prepares every package whose changelog gained entries since its release.

- it bumps the versions, minor by default, patch with `-Patch`, and only the packages named with `-PackageId`; in a
  release that mixes the two, `-PatchPackageId` names those that get a patch bump;
- it splits each changelog's top section into the new version's section and the released one, restored from its tag;
- it adds the line stating the Compze dependencies whose minimum version the release raises across a minor version,
  which a consumer's upgrade brings along (`.github/scripts/lib/DependencyFloors.ps1` says why);
- it also prepares each package at a released version that uses the internals of a package the release releases,
  and so on for the packages that use its internals, whatever `-PackageId` names. Such a package requires the exact
  version of each package whose internals it uses, so the release can't leave it behind
  (`.github/scripts/lib/ExactVersionDependencies.ps1` says why). One that gained no entries gets a patch bump;
- it adds the line naming the exact-version dependencies a version changed, to each section that needs one.

Then run `C-SimulateRelease`, which checks it all as the release will. Each section also becomes its package's
release notes on nuget.org.

## Check before the freeze, verify and merge under it

`compze-owner-rep` releases one at a time: a haigent holds its freeze while it verifies and merges its release. Keep
the freeze to one CI run, so the next release waits as little as possible.

1. **Before asking for the freeze,** on a branch up to date with main: prepare the release (above), commit the
   preparation, and run the local checks, `C-SimulateRelease` and `C-Find-ConsumersTheReleaseMayBreak` (step 4). A
   wait for machine-manager's gap here holds up no one.
2. **Ask `compze-owner-rep` for the freeze.** Once you hold it, if main has moved since you prepared, merge it, prepare
   again and commit; then start CI at once (step 3), and run the local checks again while it runs.
3. Push the branch, then run `C-Verify-ReleaseCommit -Branch <branch>` from its DevScripts module: the whole
   verification, run on GitHub alone. A Codex haigent asks its Claude peer to run the command. It starts full CI, waits
   for its run on the pushed SHA, and ends with one verdict: `Assert-CiPassedForCommit.ps1`'s, that the run ran the full
   test matrix, including Release on Linux, and every job passed; and no warnings in CI's builds. Investigate failures
   with the diagnosing-ci-flakiness skill. If the wait itself is interrupted, `C-Verify-ReleaseCommit -RunId <id>` waits
   for that run again rather than starting another.
4. `C-Find-ConsumersTheReleaseMayBreak -OutFile $env:TEMP\consumers-the-release-may-break.md` runs on the committed
   preparation, before the freeze or beside CI, never before CI under the freeze. It builds the release's packages at
   their last releases and at the commit, and lists what the release removes or changes in their public API that can break a consumer's build, with each line of the consumers
   on this machine that spells it: what compze-owner-rep tells each consumer is then checked against what the consumer
   uses, not read from the changelogs alone.
5. Send `compze-owner-rep` the SHA, packages, verification results and that report. On its go, fast-forward main in
   `C:\Dev\Compze` to that SHA and push main from there. Record the UTC time of the successful push, and tell
   `compze-owner-rep` at once: the freeze passes on at the push (Magnus, 2026-12-14). If main has advanced
   away from the branch, integrate it, review the preparation against the new release tags, verify and get the go for
   the new commit.
6. For a package release, start Create Releases immediately with `gh workflow run publish-nuget.yml --ref main -f commit=<full-sha>`.
   A Codex haigent has its Claude peer dispatch it. The workflow checks both the approved SHA and the release gate.
   A package-free merge ends at the push to main.

## Follow Create Releases

- Run `C-Wait-ForReleaseToFinishPublishing -RunId <create-releases-run-id>`. When it returns,
  tell `compze-owner-rep` immediately so it can notify consumers.
- The workflow builds Release, runs `C-Pack -CI -NoBuild`, selects the releasable packages and validates their changelogs,
  dependency floors and exact versions. One artifact supplies the same nupkg bytes to the `shared-feed`,
  `github-releases` and `nuget-org` jobs.
- `shared-feed`, which `gh run view` lists as `shared-feed / publish`, succeeds after an isolated NuGet restore from the
  public feed returns the original bytes of every version. Consumers' machines and CI can restore at this point.
  [Consumer configuration](../../../dev_docs/consumer-nuget-sources.md)
- `github-releases` starts once `shared-feed` has succeeded, and creates each version's GitHub release at the built
  commit, which tags the version. Once both jobs have succeeded, the release has finished publishing.
- `nuget-org` uses Trusted Publishing to push the versions to nuget.org, and nothing waits for it. On a partial failure,
  rerun the failed jobs of the same workflow run so they reuse its packed artifact: a rerun of `github-releases` leaves
  alone the releases it made, and a rerun of `nuget-org` skips the versions nuget.org already has. Since 2026-12-10
  nuget.org has locked the account, so `nuget-org` fails at every release; once it is unlocked, the next release's
  `nuget-org` succeeds, and a failed one can be rerun with `gh run rerun <id> --failed`.
- `website` starts once `shared-feed` has succeeded, whatever `nuget-org` did, builds DocFX on Windows from the released
  commit and publishes compze.net.
- The release doesn't remove its versions from the shared feed. A daily workflow of mlidbom/nuget-feed keeps the last
  week's versions, each package's newest 3, and what those depend on, and deletes the rest, whether nuget.org has them or
  not. [The shared feed's pruning](https://github.com/mlidbom/nuget-feed#pruning)
- **Nobody waits for `nuget-org` or `website`.** Once the command returns and you have told
  `compze-owner-rep`, the release is done for you: go on with your next work,
  or end. `compze-owner-rep` checks the run's outcome before it starts the next release, and has a failed job rerun,
  but for a `nuget-org` that failed on the account's lock.
  Magnus, 2026-12-05, on an aigent "Waiting for prune and compze.net to finish" before starting its next step: "Hmm.
  Nothing waits huh...", and on releases waiting for nuget.org: "No more waiting for nuget please".
- The shared-feed job summary records when the feed lists the versions and when NuGet restores their original bytes.
  The first 29-package release restored from the shared feed 6 minutes 47 seconds after merge. Nuget.org listed all
  versions after 1 hour 1 minute 36 seconds, including a workflow retry.
  [First release timings and cache checks](../../../dev_docs/first-shared-feed-release.md)
