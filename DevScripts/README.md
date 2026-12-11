# Compze PowerShell Development Module

PowerShell commands for Compze development workflows.

## Important: Logging Convention

**Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.**

This keeps the console clean and makes it easy to spot actual problems. Success should be silent.

## Setup

Add to your PowerShell profile (`notepad $PROFILE`):
```powershell
Import-Module C:\Dev\Compze\DevScripts\Compze.psm1 -DisableNameChecking
```

Then reload: `. $PROFILE`

## Commands

### Build & Test Workflow

C-Build, C-Pack, C-Clean and C-Compare-PublicApi build with 8 MSBuild nodes (`-maxCpuCount:8`), or one for each logical processor on a machine with fewer, where dotnet by default starts one for each logical processor, and below normal priority (`-lowPriority`), so that the rest of the machine's work comes first. C-Test runs 8 test assemblies at once by default, which is no slower than more. `dev_docs/msbuild-node-counts-of-builds-and-test-runs.md` has the measurements.

- **C-Clean** - Performs a deep clean of the Compze solution
  - `-FullGitReset` - Performs full git reset, removes all untracked files (requires clean working tree, backs up TestUsingPluggableComponentCombinations)
  - `-Verbose` - Show detailed output
  - `-WhatIf` - Preview what would be deleted by git clean (with `-FullGitReset`)

- **C-Build** - Builds the Compze solution, after bringing the project files' generated exclusions of `_docs` example code and nested projects up to date (C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders). Then says how many projects it compiled, lists the warnings that the last compile of each project it didn't compile reported, and counts the warnings in every project in its last line, `Warnings in all 110 projects: 0, ...`: MSBuild's own `0 Warning(s)` covers only the projects a build compiles, so after an up-to-date build it says nothing of the code. A project's last compile writes its warnings to an error log beside its assembly (`ErrorLog` in `Directory.Build.targets`); a project whose last compile left none is named, and left out of the count
  - `-Clean` - Deep clean before building
  - `-FullGitReset` - Full git reset before building (implies `-Clean`)
  - `-WhatIf` - Preview what would be deleted by git clean (with `-FullGitReset`)

- **C-Build-Website** - Builds the website (`src/Websites/Website`) with DocFX, as `npm run build` does but without Node.js, and fails, listing them, when DocFX reports any warning: a link, a code include or a table of contents entry that leads nowhere. For checking a docs change in one step. Silent on success; the site is in `src/Websites/Website/_site`. It doesn't compile the pages' example code: `C-Build` does, in the Website project

- **C-Test** - Runs Compze tests with proper configuration (builds by default)
  - `-NoBuild` - Skip building, just run tests
  - `-Clean` - Clean and build before testing
  - `-FullGitReset` - Full git reset, build, then test (implies `-Clean`)
  - `-SingleThreadedTesting` - Run tests single-threaded for debugging
  - `-MaxParallelAssemblies <n>` - Run at most this many test assemblies at once: by default 8, or one for each logical processor on a machine with fewer; 0 leaves it to MSBuild, which runs one for each logical processor
  - `-MaxParallelThreads <n>` - Run at most this many test classes at once within each test assembly: by default 8, or one for each logical processor, xUnit's own default, on a machine with fewer. With 8 test assemblies at once, it cut a run's processor time by 18% at the same wall time, and MySQL's DDL throughput stops rising at about 8 at once; 0 leaves it to xUnit
  - `-KeepResultsIn <folder>` - Keep each run's TRX files, with each failure's message and stack trace, under this folder. Without it, they are kept, under the temporary folder, only when a test process crashed
  - When a test process crashes, such as by `Environment.FailFast`, the console shows only `[FATAL ERROR] Xunit.Sdk.TestPipelineException`: C-Test then shows, after the failed tests, what that test assembly's run wrote to standard output, which says why, with its middle cut when it is long, and where its TRX file is
  - `-Iterations <n>` - Run suite multiple times and show summary
  - `-Combinations <combination>, ...` - Run on these combinations of pluggable components instead of those in `src/TestUsingPluggableComponentCombinations`, such as `'PgSql:Microsoft:NamedPipes'`. Writes them into each test project's copy of the file after the build, and restores every copy to exactly what it was once the run is over, also when it fails or is interrupted; the file itself is never changed. Works with `-NoBuild`. Also puts them on the `dotnet test` command line, as the MSBuild property `CompzeCombinations`, which nothing reads, so that a list of processes shows them
  - `-Filter <filter>` - Run only the tests that match, passed to `dotnet test --filter`, such as `"FullyQualifiedName~CQRS.TaggregateStores"`. A filter that matches no test fails the run. Starts the test hosts of only the test projects whose built assemblies hold a class and method whose names, as `<class>.<method>`, the filter can match, through a solution filter of them alone; a nested class is joined to the class it is nested in with a `+`
  - `-WhatIf` - Preview what would be deleted by git clean (with `-FullGitReset`)

- **DbPool's commands** - C-Start-DbPoolService, C-Stop-DbPoolService, C-Update-InstalledDbPoolService and C-Watch-DbPool moved with DbPool to its own repository, [mlidbom/Compze.DbPool](https://github.com/mlidbom/Compze.DbPool), in its DevScripts/Compze.DbPool.psm1.

### The across-machines lab

Trying Compze's endpoints across machines: the lab machine is a Hyper-V virtual machine, in `C:\CompzeVMLab`, and the lab program (`test/Compze.Tests.AcrossMachines.Lab`) hosts an endpoint over TCP in it and converses with that endpoint from the host: the machine whose Hyper-V runs the lab machine. The commands need membership of the Hyper-V Administrators group.

The lab machine and its host share a network of their own, the same on every host: the Hyper-V switch `Lab NAT`, an Internal switch whose subnet, 10.77.42.0/24, the host translates to its own network, so that the lab machine reaches the internet through it. The host is 10.77.42.1 there. Nothing hands addresses out on it, so the lab machine keeps the address reserved for it, 10.77.42.10, in its own Windows: `C-VM-CreateLabMachine` sets it. The host's firewall lets in whatever comes from the subnet, through the rule "Lab NAT guests may reach this computer".

The switch, the translation and the firewall rule are set up once for each host, from an elevated process, and stay as they are when the host restarts: `dev_docs/hyperv-nat-network.md` says how. No `C-VM-*` command makes them: how far its virtual machines may reach into a computer is its owner's decision. `C-VM-TestLabNetwork` tells whether the lab machine and the host reach each other. (Until 2026-12-02 the lab machine was on Hyper-V's Default Switch, whose subnet and network adapter Windows makes anew each time the host starts: the host's firewall rule named that adapter, and held until the next restart.)

#### The lab machine on another machine's Hyper-V

The host is this computer, unless `C:\CompzeVMLab\hyper-v-host.json` names another, such as a workstation nobody works at, so that the lab machine takes its memory from that machine: `{ "ComputerName": "192.168.0.11", "CredentialFile": "<a credential of an administrator there, saved here with Export-Clixml>" }`. Then every `C-VM-*` command runs there: what it reads from the repository is copied there, to `C:\CompzeVMLab\hyper-v-host-scripts\<worktree>`, the command runs there in PowerShell 7 over WinRM, what it writes is shown here, and what it returns is returned here. Both sides of a conversation run there, so an address a command returns is one only that host reaches. `-OnThisMachine`, on any `C-VM-*` command, uses a lab machine on this computer instead, which is left as it is. Deskmancer names its Hyper-V host for its build VMs in a file of the same name and fields.

What the other machine needs, as threadripper was set up on 2026-11-16 (mostly for Deskmancer, whose setup notes are in its `Deskmancer.LiveDesktopSpecifications/dev_docs/hyper-v-build-matrix/overview.md`):

- **WinRM** (`Enable-PSRemoting`, its network profile Private), its address in this computer's WinRM `TrustedHosts`, and its `C$` share reachable from here.
- **PowerShell 7 and the .NET runtime the projects target.**
- **This computer's Hyper-V guardian certificates**, imported into its `Shielded VM Local Certificates` store: the source machine's virtual TPM is sealed to them, and so is the lab machine's.
- **Its own copy of the source machine and the guest credential** that `C-VM-CreateLabMachine` clones and copies, at the same paths, the credential saved there by Deskmancer's `D-VM-SaveGuestCredential`: its password is encrypted with each machine's own DPAPI key, so a copy decrypts only on the machine it was saved on, and there with no one signed in. Until 2026-12-11 it was encrypted for one user, with `Export-Clixml`, and every `C-VM-*` command failed after each restart of the host, such as Windows Update's, until that user signed in there. The cost: any program on the machine can read the lab guest's password.
- **Its own lab machine,** made there by `C-VM-CreateLabMachine`, and its own `Lab NAT` network, set up as above.

- **C-VM-CreateLabMachine** - Creates the lab machine as a clone of another virtual machine's checkpoint, prepares its Windows (computer name, no automatic updates, its address on the lab network, firewall, the host's .NET runtime and no ASP.NET Core runtime) and takes the `baseline` checkpoint. Run once; takes a few minutes
  - `-SourceMachine`, `-SourceCheckpoint`, `-SourceGuestCredentialPath` - What to clone; by default the baseline of Deskmancer's Windows 11 24H2 machine

- **C-VM-StartLabMachineFromBaseline** - Restores the `baseline` checkpoint, boots the lab machine and waits until its Windows is up. Whatever ran in it before is discarded
  - `-GuestClockAheadByMinutes <n>` - Sets the lab machine's clock that many minutes ahead of the host's, behind it when negative, and keeps it there, for trying Compze between machines whose clocks disagree

- **C-VM-TestLabNetwork** - Tries the network between the host and the lab machine, each way, and a download from the internet from both; writes how each went. Run it when the two cannot reach each other, or when a download in the lab machine stalls
  - `-FileToDownload` - The address of the file both sides download

- **C-VM-StartLabEndpoint** - Copies the built lab program into the lab machine and starts it there serving the lab endpoint; returns the endpoint's address, which the lab program's `converse` command on the host takes
  - `-RegistryServerListensAt` - The address and port of the lab's registry server, such as `10.77.42.1:51000`: the lab endpoint then participates in the lab registry there, whether or not the server is up yet

- **C-VM-ConverseWhileTheLabMachineVanishes** - Holds a conversation with the lab endpoint from the host while the lab machine is made to vanish and to come back, and writes one timeline: what was done to the machine, and what each tuery experienced
  - `-LabEndpointAddress` - Converse as a pure client told the lab endpoint's address: the address `C-VM-StartLabEndpoint` returned
  - `-ThroughRegistry` - Converse as an endpoint that is told no address: it hosts the lab's registry server on this computer and finds the lab endpoint through the lab registry. The command starts the lab endpoint itself
  - `-Vanish` - `Pause`, `DisconnectNetwork`, `TurnOff`, `KillLabProgram`, or with `-ThroughRegistry` also `RestartLabProgram`; `Never` does nothing to the machine, for a conversation to compare the others with
  - `-KeepTheGuestInTheHostsNeighborCache` - Gives the host a permanent entry for the lab machine in its neighbor cache during the run. Without it the host's Windows marks a lab machine that stopped answering unreachable after about ten seconds, and then sends nothing more to it on their network until the lab machine itself asks for the host: after a pause the host's first connects go unanswered for ten seconds or more, whatever Compze does. With it the host goes on sending, as to a machine beyond a router
  - `-ConversationOptions` - Options for the lab program's `converse` command, such as `'--tueries-per-round', '8'`
  - `-SecondsBeforeVanishing`, `-SecondsVanished`, `-SecondsAfterComingBack`, `-FailuresInFull`

- **C-VM-RemoveLabMachine** - Removes the lab machine, its checkpoints and its disk

### Packing & Releasing

- `C-Verify-ReleaseCommit [-Branch <branch>]` verifies the pushed commit a release is to be made from: it starts full CI on the pushed branch, waits for that run, and reports the release gate's verdict on the pushed SHA and the warnings CI's builds reported, of which a release has none. `C-Verify-ReleaseCommit -RunId <id>` waits for a run already started, such as after an interrupted wait.
- `C-Wait-ForReleaseToFinishPublishing [-RunId <id>]` waits for Create Releases to publish to the shared feed and create the GitHub releases. The default is the latest run on main.

C-Prepare-Release, C-SimulateRelease, C-Acknowledge-UnreleasedChanges and the release checks
(`.github/scripts/Invoke-ReleaseChecks.ps1`) are specified by scenarios: `.github/scripts/ReleaseScripts.Specifications`, which
C-Test and CI run. Each builds a small throwaway repository with packages, versions, changelogs and release tags, runs a command
on it, and asserts what it does. A change to these commands, or to the checks, gets its scenario there.

- **C-Publish-TrialBuild** `-Label <label>` builds a numbered trial from the branch's committed changes in a temporary
  worktree and publishes the changed packages and their required dependents to this machine's pending-release feed.
- **C-Remove-TrialBuild** `-Label <label>` removes all numbered builds of that label from the feed and NuGet global
  packages folder.

- **C-Pack** - Packs every package into the local `nupkgs/` feed that Compze's focused solutions restore from
  - Default: timestamped dev versions (`0.6.0-alpha.dev.20261110093000`), each a fresh NuGet cache entry
  - `-CI` - Real versions, as the release workflow packs them, each with its changelog section for its version as its release notes (what nuget.org's package page shows)
  - `-NoBuild` - Pack without building first

- **C-Compare-PublicApi** - Lists the public API changes between two commits, project by project: every public and protected type and member added, removed or changed, from the declarations DocFX's metadata step gives them. For a review of a branch's public API, and for a release's changelog
  - Default: the working tree against its merge-base with `main`, the projects under `src` with changed files
  - `-Base`, `-Head` (a commit, checked out in a temporary worktree), `-Projects` (names, wildcards allowed), `-OutFile` (markdown)
  - `-SinceRelease` - each package against its last release before `-Head` instead of `-Base`: what a release changes. By default, the packages changed since their last release, and those never released
  - A type that moved to another namespace or project, or was renamed, is listed once, with its member changes, when evidence pairs it with what it was: its file (git's rename detection, or the file of a type already paired), or its namespace's move (a project's rename, or a type already paired); the report says what each pairing rests on
  - DocFX skips the members of C# 14 extension blocks: they are read from the built assemblies, and listed under their static class as `extension(<receiver>) <member>`
  - DocFX is the version `.config/dotnet-tools.json` names, which it restores

- **C-Find-ConsumersTheReleaseMayBreak** - Lists what a release removes or changes in its packages' public API that can break a consumer's build, as `C-Compare-PublicApi -SinceRelease` compares them, and each line of the consumers on this machine that spells its simple name. For checking what a release's announcement tells each consumer against what the consumer uses
  - Default: the release at `HEAD`, searched in the main checkouts beside Compze's that reference one of the release's packages or a package that depends on one
  - `-Commit` (the release's commit, released already or not), `-Repositories` (the consumers to search), `-OutFile` (markdown)

- **C-Get-PackagesChangedSinceTheirRelease** - Lists the packages whose shipped files or shipped dependencies changed since their last release tag, and those never released: for each, whether its version is bumped and its changelog changed since the tag, the files that changed, and the dependencies its nuspec would state differently, such as a version that `CompzePackagesFromOtherRepositories.props` sets (`.github/scripts/lib/ShippedDependencies.ps1`). For checking, before a release, that no package changed without changelog entries and a bump. File changes acknowledged in `.github/scripts/AcknowledgedUnreleasedChanges.txt` (see C-Acknowledge-UnreleasedChanges) aren't listed
  - `-PackageId` to limit the list

- **C-Acknowledge-UnreleasedChanges** `<PackageId>, ... -Reason '<why>'` - Records that packages' changes since their release ship nothing a consumer sees (comments only, build settings that produce the same result), so that a release may leave them at their released version, which C-Prepare-Release, C-SimulateRelease and the Create Releases workflow otherwise refuse
  - Writes each package's line in `.github/scripts/AcknowledgedUnreleasedChanges.txt`: the package, HEAD's commit, and the reason. It lasts until the package is next released, since only the changes after that commit count. Commit the file with the release
  - It covers changed files only: a changed shipped dependency always ships, and only a release clears it
  - It only records: it prepares and checks nothing

- **C-Prepare-Release** - Prepares the next release of every package whose changelog gained entries since its release: bumps its version (minor, or patch with `-Patch`), splits its changelog's top section into the new version's section and the released one, then packs and adds the lines stating the dependency floors the version raises across a minor version and the exact-version dependencies it changes
  - `-PackageId` to prepare only these packages
  - Refuses, changing nothing, while a Create Releases run hasn't finished publishing: its shared-feed and github-releases jobs take minutes, and until they're done the preparation would take that release's versions for its own (`.github/scripts/lib/ReleaseRunsStillPublishing.ps1`). So the next release's preparation can start the moment the preceding one is on main
  - Refuses, changing nothing, when a package it doesn't prepare has shipped files or shipped dependencies that changed since its release tag: the release would leave it at its released version. The refusal names each package and its changed files and dependencies. Either give the package a changelog entry, so that it is prepared, or, when its changed files ship nothing a consumer sees (comments only, build settings that produce the same result), acknowledge them with C-Acknowledge-UnreleasedChanges. A changed dependency always ships: only a release clears it. Preparing a package's release removes its acknowledgement
  - With nothing to release, it says so and refuses nothing

- **C-SimulateRelease** - Packs with real versions and runs the release's checks, as Create Releases runs them before publishing (`.github/scripts/Invoke-ReleaseChecks.ps1`): which packages are new, their changelog entries and the post-release binding check (`.github/scripts/PostReleaseBindingCheck/README.md`); it shows each new package's release notes
  - `-NoBuild`, `-NoPack`, `-NoSummary`
  - Refuses a changelog section that misstates the dependency floors its version raises across a minor version or the exact-version dependencies it changes, and prints the line to write (`.github/scripts/lib/DependencyFloors.ps1` and `ExactVersionDependencies.ps1` say why)
  - Refuses, before anything else, while a Create Releases run hasn't finished publishing, as C-Prepare-Release and the release itself do
  - Refuses, before packing, a package the release doesn't release whose shipped files changed since its release tag, unless the changes are acknowledged, or whose shipped dependencies changed since then, as C-Prepare-Release does; the Create Releases workflow refuses it too
  - The real release is the Create Releases workflow (`.github/workflows/publish-nuget.yml`), run by hand only after a CI run that covers the commit has passed: see `.claude/rules/02-universal-compze/100-releasing.md`

- **C-Publish-ToPendingReleaseFeed** - Publish prepared package versions for a local migration. The local pending-release feed also holds trial builds. Create Releases publishes ordinary releases to the shared feed.
  - Packs what HEAD holds, in a temporary clean worktree of HEAD, so a published version is frozen to the code that ships; uncommitted changes in the checkout don't stop it, and are not published
  - `-Replace` - Replace a published version whose package source changed since (also purges the old build from the NuGet cache)
  - Push a consumer that references this version once the shared feed or nuget.org serves it

- **C-Clear-ReleasedLocalBuilds** - Removes every local build of a version a release has published, on the shared feed or nuget.org, from the pending-release feed and the NuGet global packages folder, so restores take the published build; reports versions still pending. A user-level SessionStart hook runs it in every Claude session

- **C-Upgrade-CompzePackages** - Run in a repository that uses Compze, to upgrade its Compze packages, every one to its newest version together: each release checks its packages against the newest published version of every other Compze package, so the newest versions were checked together. Raises every Compze `PackageVersion` line, in every `Directory.Packages.props` of the repository, to the newest version on the shared feed or nuget.org; replaces each retired package (`RetiredNuGetPackageIds.txt`) with the package that replaced it, in the `Directory.Packages.props` files and the sprojs' `PackageReference` items; restores the solution; and prints each package it raised, from and to which version, with its changelog's sections in between, as the commit that built the newest version has them, read from GitHub. Specified by the CompzePackagesUpgrade scenarios of `.github/scripts/ReleaseScripts.Specifications`
  - `-Solution` - The solution to restore, when the current directory doesn't hold exactly one

- **C-Get-CompzeUpgradeReport** - Run in a repository that uses Compze, before upgrading its Compze packages. From each project's restore graph: each Compze package its solution uses, at the version the solution names (a direct reference, or a pinned `PackageVersion` line, in each `Directory.Packages.props` its projects take their versions from) and the newest across nuget.org, the shared release feed and the local pending-release feed, marking shared-feed releases and local-only builds; which versions CI can restore when a branch is pushed; how the solution sets its versions, recommending transitive pinning where central package management lacks it; the packages its projects resolve at different versions, with the chain that holds each older one there and whether a release checked the package holding it beside the newer version, judged as for the packages an upgrade leaves behind, so both say the same of a pair; and for each upgrade the `PackageVersion` line to raise in each `Directory.Packages.props` that names it, the other Compze packages it brings along (calling out a patch that brings a minor version, and the lines or references to raise to avoid NU1605, NU1109 or a runtime break), the Compze packages it leaves behind at versions built against older ones (whether each may use their internals, whether a Compze release checked it beside the new versions, marking one on internals that none checked UNCHECKED, ON INTERNALS, and the version of it to upgrade to as well), and the changelog sections in between, as released; and the Compze versions that the repository's other files name, each `Directory.Packages.props` and sproj the solution doesn't use. It reads each release in the repository that released it, which the version's package names: this Compze checkout, or a clone of a repository a package family moved to, such as mlidbom/Compze.DbPool (Get-CompzeReleaseRepositories). Specified by the UpgradeReport scenarios of `.github/scripts/ReleaseScripts.Specifications`, which run it in a repository that uses packages of scenario release repositories
  - `-Solution` - The solution to report on, when the current directory doesn't hold exactly one

- **C-Clear-NuGetCache** - Removes all cached Compze packages from the NuGet global packages folder, so focused solutions pick up freshly packed versions

### Code Quality & Structure

- **C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders** - Ensures .csproj files exclude .cs files from projects in subfolders and properly handle _docs folders

- **C-Fix-CsFileEncodings** - Converts .cs files to UTF-8 without BOM encoding
  - `-Path` - Path to scan (defaults to src)
  - `-FilePattern` - File pattern to match (defaults to *.cs)
  - `-WhatIf` - Preview changes without applying

- **C-Validate-SolutionStructure** - Validates the Compze solution structure: every root `.slnx` names only project files that exist, and every project has the flat layout. Silent when it is sound; fails, listing the violations, when not. C-Build runs it before building, and CI's build-and-test action runs the same checks (`.github/scripts/Assert-SolutionStructure.ps1`)

- **C-Get-PublicApiUsage** - Lists who uses each public type and member of Compze's libraries, and what few or none use: for each library, what no other Compze library references and at most `-MaxUsers` (1 by default) of the repositories that use Compze's packages use, with its uses in its own library, in Compze's tests (its own specifications told apart from the other test projects) and in the published docs, the samples and DevScripts. For the question whether a type or member belongs in Compze, such as before a library goes stable. Builds first
  - Uses by other Compze libraries and by the repositories' builds come from the compiled assemblies, exactly; uses in the repositories' tracked source are marked `~`, as another type's member of the same name counts too. The report says how old each repository's builds are
  - `-Repositories` - Defaults to the git repositories beside Compze's main checkout, worktrees left out; those that reference no Compze package are named and skipped
  - `-Projects` (names, wildcards allowed), `-NoBuild`, `-OutFile` (markdown), `-TsvFile` (every public type and member with its users)

- **C-Get-AssemblyUses** - Lists every type and member the compiled assemblies of the `-Consumer` sprojs use of those of the `-Provider` sprojs (every library under src by default), with each member's signature, and whether each is public or internal to the assembly that declares it. For what crosses an InternalsVisibleTo grant, what a package must copy or another make public before it moves to another repository, and whether a step of such work left a use behind. Read from the metadata, exactly: overloads are matched by signature. Builds first
  - `-InternalOnly` lists only the uses of internals, `-NoBuild` reads the assemblies as last built

### Project Management

Each command keeps the flat layout, `src/<ProjectName>/<ProjectName>.csproj` or the same under `test/`, and ends by syncing
FlexRef, so that the references it changed are flex references. `Get-Help <command> -Full` says what each does.
Their specifications, `DevScripts/DevScripts.Specifications`, run each in a throwaway repository laid out as Compze's, and
build its solution after.

- **C-Create-Project** - Creates a project, under `test/` when its name is a test project's, and adds it beside its
  neighbour, the project whose name shares the most leading parts with its name, in every solution that holds the neighbour
  - `-ProjectName` - Full name of the project to create (e.g., "Compze.Wiring.Testing")

- **C-Rename-Project** - Renames a project, its folder and NCrunch project file, and every path, flex reference and
  InternalsVisibleTo that names it; leaves its namespaces alone
  - `-Old` - Current project name (e.g., "Compze.Tessaging.Hosting.Configuration")
  - `-New` - New project name (e.g., "Compze.Common.Configuration")

- **C-Merge-Project** - Merges a project into another, by default its parent by name: moves its files, references and
  grants of access to its internals into the target, and points every reference to it at the target
  - `-Project` - The project to merge; `-Into` - the project to merge it into; `-Folder` - where its files go there

- **C-Split-Project** - Creates a project beside another, moves the other's subfolder named for it into it, and gives it
  the other's references
  - `-SourceProject`, `-SplitProject`; `-SplitProjectReferencesSourceProject` or `-SourceProjectReferencesSplitProject`

- **C-Delete-Project** - Deletes a project, its lines in the solutions, and every reference to it
  - `-Project`; `-ReplaceReferencesWith` - a project to reference instead

### Pluggable Components

- **C-Get-PluggableComponents** - Displays the currently active pluggable component combinations

- **C-Set-PluggableComponents** - Configures which SQL layers and DI containers to test
  - Individual switches: `-MicrosoftSqlServer`, `-MySql`, `-PostgreSql`
  - Container switches: `-Microsoft`, `-Autofac`
  - Convenience switches: `-AllSqlLayers`, `-AllContainers`, `-AllPermutations`
  - `-SetAsDefaults` - Save configuration as default

- **C-Set-TestDatabaseServers** - Chooses the machine whose SQL Server, PostgreSQL and MySQL the tests use, through the DbPool's three `COMPOSABLE_*_DATABASE_POOL_MASTER_CONNECTIONSTRING` user environment variables. Without a switch, shows the current choice. Restart Rider (NCrunch) and terminals afterwards
  - `-Computer` - Another machine on the network, such as `threadripper`: changes nothing unless all three servers answer there
  - `-ThisMachine` - This machine's servers

### Utility

- **C-Get-Commands** - Lists all Compze module commands with their syntax

- **C-Reload-Module** - Reloads the Compze PowerShell module and profile

- **C-Kill-ZombieDevProcesses** - Kills hung test executables that are locking files
  - `-Force` - Kill without confirmation
  - `-WhatIf` - Preview what would be killed
