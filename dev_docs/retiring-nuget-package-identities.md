# Retiring a NuGet package identity

Renaming a packable project, folding one project into another, or deleting one, all leave the same thing
behind: a package id on nuget.org that we will never publish under again. It keeps showing up in search,
it keeps resolving as a real package, and nothing about it says "this moved". Retiring the identity is the
step that closes that gap.

## What retiring means

nuget.org does not support deleting a package — deleting would break every build that restores it. What it
supports is **unlisting**: the version stops appearing in search and stops taking part in version
resolution, but it still exists and still restores by exact version. So unlisting costs existing consumers
nothing and stops new adoption of an identity we have abandoned.

Two consequences worth knowing before you run anything:

- **Unlisting is one-way from the command line.** nuget.org offers no API to re-list; re-listing is a
  per-version checkbox on the website. Read the plan before executing it.
- **Unlisting says nothing about where the package went.** For that there is **deprecation** — see below.

## The record: `RetiredNuGetPackageIds.txt`

One file at the repository root, one line per retired id, naming what replaced it. Nothing gets unlisted
that is not recorded there. That is deliberate: an automatic "listed on nuget.org but not in the solution"
diff would also catch every Compze package published from its own repository, and unlisting one of those
would be very hard to undo.

## The two commands

Both live in DevScripts, so import the module first:

```powershell
Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking
```

**`C-Get-RetiredNuGetPackageStatus`** — reads only. Compares the record against the solution and against
nuget.org, and reports the three ways they can disagree: an id recorded as retired that a project now
publishes (RECLAIMED), an id still listed on nuget.org with no project left in the solution (UNRECORDED),
and a recorded id that still has listed versions (AWAITING UNLISTING). Run it after any release wave that
renamed or removed a packable project.

**`C-Unlist-RetiredNuGetPackages`** — prints the plan and stops. It rejects the operation if any recorded id
belongs to a csproj in the solution. With `-Execute` it carries the plan out, which the workflow below does.

nuget.org's search index takes a few minutes to catch up, so re-run the status command after that rather
than immediately.

## Unlisting: the workflow `unlist-retired-nuget-packages.yml`

Read the plan first, then unlist what main records as retired:

```powershell
C-Unlist-RetiredNuGetPackages
gh workflow run unlist-retired-nuget-packages.yml --repo mlidbom/Compze -f execute=true
```

Without `-f execute=true`, the run prints the plan, as the command does here. nuget.org accepts about 250 requests to unlist
in an hour, also when each run has a key of its own. So a run unlists at most 250 versions, and says how many are left. Start
the next one an hour later.

The run gets its key through nuget.org Trusted Publishing. The policy `Compze: unlist retired packages` on nuget.org trusts
this workflow file, and allows only unlisting, of `Compze.*`. Magnus keeps it for this (2027-01-01, topic
7bef0421452645fd8201c9a4e60622c7). `publish-nuget.yml` has a policy of its own that allows only pushing: a key that could do
both would let a broken release hide packages.

Retiring stays a deliberate action: nothing starts the workflow but a person or an aigent, on Magnus's go.

## Deprecate before unlisting, when the successor matters

Deprecation and unlisting solve different halves of the problem:

| | Unlisting | Deprecation |
|---|---|---|
| Hides from search | yes | no |
| Informs existing consumers | no | yes — reason and successor package |
| Surfaces in tooling | no | `dotnet list package --deprecated`, Visual Studio |
| Scriptable | yes | **no — website only** |

So for a renamed package, deprecating it with its successor is the more useful signal, and unlisting is
what stops new adoption. Doing both is normal. Deprecation is nuget.org → **Manage packages** →
**Deprecation**, where "Select all versions", reason **Legacy**, and an alternate package handles a whole
id in one pass. The successor to name is the one recorded in `RetiredNuGetPackageIds.txt`.

There is also a **popularity transfer** — a manual application to `account@nuget.org` that moves a
deprecated id's search ranking to its successor. It requires all versions deprecated and pointing at the
successor, and a **stable** version of the successor, so it is out of reach while everything is `0.x-alpha`.
Worth remembering for the 1.0 wave.
