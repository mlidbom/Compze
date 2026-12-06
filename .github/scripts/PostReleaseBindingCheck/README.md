# The post-release binding check

Fails a release when, once it is out, a package it publishes and another Compze package the public feeds serve would fail
at runtime against each other.

## Why it exists

A release publishes only the packages that changed. A consumer that upgrades them runs them together with the other Compze
packages exactly as they were published. Nothing in Compze's own build runs that mix: the solution builds every package
against the source of the others. So two kinds of break go unnoticed until a consumer meets them at runtime, as a
`TypeLoadException`, `MissingMethodException` or `MemberAccessException`:

- **A released package uses what the release removes or changes.** Compze.Internals.Logging 0.5.0-alpha removed the
  `Logger` class, which the released Compze.Internals.Logging.Serilog 0.4.1-alpha extends.
- **A package of the release relies on a change in another package that was never released**, because that package's
  version wasn't bumped.

Compze's dependency versions have no upper bound (`version="0.4.1-alpha"` means 0.4.1-alpha or newer), so NuGet
resolves either mix without a word.

## What it checks

The *post-release package set*: for each Compze package, the newest version a consumer gets once the release is out.
That's the release's own build of each package it publishes, and the newest published version of every other package:
the newest on either public feed, nuget.org or the shared feed (`../lib/PublicFeeds.ps1`). The shared feed serves a
release minutes after its merge, so the next release can start before nuget.org serves the one before it.
Every assembly in the set is checked against the other packages of the set:

- **References** (`Checks/ReferenceCheck.cs`): every type, method and field it uses in another package exists there, with
  the signature it was compiled against, and is accessible to it (public, protected, or internal with
  `InternalsVisibleTo` granted to it, as Compze's libraries grant each other). The references are resolved as the runtime
  binds them, through type forwarders and base classes, so moving a member to a base class is fine.
- **Type loading** (`Checks/TypeLoadCheck.cs`): no class it derives from in another package is sealed, and each of its
  concrete types implements every abstract member of the interfaces and base classes it inherits from other packages,
  including members added after it was compiled.

## What fails the release

A release answers for what it changes. Only a failure that involves a package of the release fails it: one the release
causes, or one it could fix by publishing the other package too. A failure between two published packages is there before
the release and after it, whatever the release publishes. The check reports it, in a section of its own, and lets the
release pass. When Compze.Must 0.14.0-alpha was published, the check found failures between Compze's discontinued SQLite
packages and Compze's newer releases, none of which involved Must.

## What it doesn't check

- **Behavior.** That a reference still resolves doesn't mean it still does the same thing. Logging 0.5.0-alpha also
  changed how a plain-text message reaches the backend; only tests catch that.
- **Older versions.** Only the newest version of each package is checked: what a consumer that upgrades gets. A consumer
  pinned to an older release of one package can still break. So can a consumer that restores from nuget.org alone, without
  the shared feed, in the minutes when nuget.org serves a release but not yet the one before it: it gets an older version
  of a package of that earlier release beside the newer release.
- **What is inherited through types outside the set**, such as `IDisposable`'s members, or a base class from another
  library. The check sees only the Compze packages.

## Where it runs

`Invoke-PostReleaseBindingCheck.ps1` downloads the published builds, each from the public feed that has it, and runs this
tool. It runs before anything is published:

- in `Invoke-ReleaseChecks.ps1`, so in the Create Releases workflow and in `C-SimulateRelease`;
- in `C-Publish-ToPendingReleaseFeed`, since a consumer on this machine would get the same failures.

Compze.Utilities' publish workflow runs it too, at a commit of Compze it pins, through its `binding_check.py`.

To run it by hand: `dotnet run --project .github/scripts/PostReleaseBindingCheck -- --this-release <nupkg>... --published <nupkg>...`.
It is silent when the set binds. Otherwise it prints each failure, grouped by the pair of packages it is between: first
those that involve a package of the release, then those between published packages. It exits with 1 when there is a
failure of the first kind, and with 0 otherwise.

## When it fails

The failure names the type or member and the two packages. What to do depends on the case:

- **Release the package that would fail as well**, built against the new code: bump its version and add a changelog
  entry. The usual fix.
- **Keep what the release removed**, when consumers are likely to stay on the released package.
- For a package of the release that relies on an unreleased change: **release the package it relies on**.

## Tests

`../PostReleaseBindingCheck.Specifications` compiles small libraries in two versions, packs them into nupkgs, and
checks the set they make. What fails a release, and what the tool prints, it specifies by running the tool from its
command line.
