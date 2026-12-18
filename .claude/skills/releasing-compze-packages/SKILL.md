---
name: releasing-compze-packages
description: >-
  Prepare a Compze release on its work branch, verify the release commit, publish all of Compze's packages at its one
  version when the branch merges to main, to the shared feed and nuget.org, and follow the release through compze.net.
  Use before preparing a release, changing Compze's version, or shipping packages to a consumer.
---

# Release Compze when its branch merges to main

Magnus gave standing approval on 2026-12-02, topic `b205074208c54f1289c06957e6bb53fe`.
The haigent prepares and verifies the release on its branch. `compze-owner-rep` reviews the exact commit and gives the go
for its fast-forward to main and release. A merge that doesn't raise Compze's version publishes nothing.

No step of a release waits for nuget.org, nor for the release before it to finish publishing: the next release's
preparation can start the moment the preceding one is on main.

## One version for all of Compze's packages

Every release publishes every Compze package, about 50, at one version, the one `CompzeVersion.props` sets, whatever
changed (Magnus, 2026-12-18, topic `b31487ed146f4a018724239fe21d2bc7`). A consumer upgrades them together, all to one
version. No project file states a version of its own. On main the version is the one last released. Compze.Utilities,
Compze.DbPool and Compze.Build.FlexRef keep versions of their own: Compze takes theirs as
`CompzePackagesFromOtherRepositories.props` sets them.

**Raise the minor version when any package changes something a consumer meets, the patch version otherwise**
(Magnus's rule, kept for one version on 2026-12-18, topic `cc6507e534f142f7a0886379d1036a4e`). "Breaking" is not the
trigger: narrowing a member nobody outside the type could call, or moving types into `_internal` namespaces, is a patch.
`C-Compare-PublicApi -SinceRelease` lists every public API change since each package's last release: with none, and no
behavior a consumer meets changed, the release is a patch.

## Changelog entries are files of their own

Each change gets its changelog entry as it is made, in a file of its own, `src/<PackageId>/changelog-entries/<any
name>.md`: one entry or more, each a Markdown list item, as in the changelog. Two branches never change the same file, so
entries merge without conflicts, and none lands in a released section (Magnus, 2026-12-18, topic
`b347eb9ea84144e3996b65b4944bce72`). The release moves them into its section, in the order of their file names.

`src/<PackageId>/CHANGELOG.md` holds only the released versions' sections, each as its release published it, and the
prepared one: never add to one or edit it. A new package gets its changelog, its title and preamble with no section, and
an entry file such as `- The first release.`

## Prepare after the last merge of main

`C-Prepare-Release` prepares the release: `-Patch` for a patch, `-Version <version>` for any other version.

- It raises `CompzeVersion.props` above main's version.
- It gives each changelog a section for the version at its top, holding the package's entry files, which it deletes. A
  package with none gets the entry "No changes of its own: every release publishes all of Compze's packages."
- Running it again is safe: the entries added since join the new section, and with another bump, or after main has
  released meanwhile, the section is renamed for the new version.

It refuses, changing nothing, when main has commits the branch hasn't merged, when no changelog has entries, when the
version isn't above every version released, and when a section of a released version differs from what its release
published. That refusal names each entry the release didn't publish: move it to an entry file.

Then run `C-SimulateRelease`, which checks it all as the release will: every package at the one version, each changelog
with a section for it, no released section changed, and no entry file left. Each section becomes its package's release
notes.

## Check before the freeze, verify and merge under it

`compze-owner-rep` releases one at a time: a haigent holds its freeze while it verifies and merges its release. Keep
the freeze to one CI run, so the next release waits as little as possible. Until you hold the freeze, commit nothing on
main, memories included: commit them on your branch.

1. **Before asking for the freeze,** on a branch up to date with main: prepare the release (above), commit the
   preparation, and run the local checks, `C-SimulateRelease` and `C-Find-ConsumersTheReleaseMayBreak` (step 4). A
   wait for machine-manager here holds up no one.
2. **Ask `compze-owner-rep` for the freeze,** with the SHA, the version, the package count and your local checks. Once
   you hold it, if main has moved since you prepared, prepare again on it: revert your preparation commit, which brings
   your entry files back, merge main, run `C-Prepare-Release` and commit. Then verify the pushed commit at once and run the
   local checks again while it runs. Merged over a preparation, a release main made meanwhile would conflict with it in
   every changelog.
3. Push the branch, then run `C-Verify-ReleaseCommit -Branch <branch>` from its DevScripts module: the whole
   verification, run on GitHub alone. A Codex haigent asks its Claude peer to run the command. It uses full CI that
   passed on the pushed commit or an ancestor that differs only in files CI ignores. Otherwise it waits for a covering
   run in progress or starts full CI. Verification requires the same full matrix as `Assert-CiPassedForCommit.ps1`,
   including Release on Linux, and no warnings in the covering run's builds. Investigate failures
   with the diagnosing-ci-flakiness skill. If the wait itself is interrupted, `C-Verify-ReleaseCommit -RunId <id>` waits
   for that run again rather than starting another.
4. `C-Find-ConsumersTheReleaseMayBreak -OutFile $env:TEMP\consumers-the-release-may-break.md` runs on the committed
   preparation, before the freeze or beside CI, never before CI under the freeze. It builds the release's packages at
   their last releases and at the commit, and lists what the release removes or changes in their public API that can
   break a consumer's build, with each line of the consumers on this machine that spells it: what compze-owner-rep tells
   each consumer is then checked against what the consumer uses, not read from the changelogs alone.
5. Send `compze-owner-rep` the SHA, the version, verification results and that report. On its go, fast-forward main in
   `C:\Dev\Compze` to that SHA and push main from there. First check that the checkout's main is origin/main, and push
   only if `git merge --ff-only` succeeded, never chained behind it: a refused fast-forward pushes whatever main held.
   Record the UTC time of the successful push, and tell `compze-owner-rep` at once: the freeze passes on at the push
   (Magnus, 2026-12-14). If main has advanced away from the branch, prepare again on it, as in step 2, verify and get the
   go for the new commit.
6. For a release, start Create Releases immediately with `gh workflow run publish-nuget.yml --ref main -f commit=<full-sha>`.
   A Codex haigent has its Claude peer dispatch it. The workflow checks both the approved SHA and the release gate.
   A merge that doesn't raise the version ends at the push to main.

## Follow Create Releases

- Run `C-Wait-ForReleaseToFinishPublishing -RunId <create-releases-run-id>`. When it returns,
  tell `compze-owner-rep` immediately so it can notify consumers.
- The workflow builds Release, runs `C-Pack -CI -NoBuild`, refuses a package packed at another version than Compze's,
  selects the packages whose version has no release tag, and checks that each has its changelog section. One artifact
  supplies the same nupkg bytes to the `shared-feed`, `github-releases` and `nuget-org` jobs.
- `shared-feed`, which `gh run view` lists as `shared-feed / publish`, succeeds after an isolated NuGet restore from the
  public feed returns the original bytes of every version. Consumers' machines and CI can restore at this point.
  [Consumer configuration](../../../dev_docs/consumer-nuget-sources.md)
- `github-releases` starts once `shared-feed` has succeeded, and creates each package's GitHub release at the built
  commit, which tags its version, `<PackageId>/v<version>`. Once both jobs have succeeded, the release has finished
  publishing.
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
