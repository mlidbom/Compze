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

Every command that builds, packs or cleans the solution, such as C-Build, C-Pack, C-Clean, C-Test's build, C-Prepare-Release and C-Compare-PublicApi, builds with 8 MSBuild nodes (`-maxCpuCount:8`), or one for each logical processor on a machine with fewer, where dotnet by default starts one for each logical processor, and below normal priority (`-lowPriority`), so that the rest of the machine's work comes first. `-MaxCpuCount <n>` on each of them sets the node count. MSBuild keeps its nodes after a build, for the next to reuse, unless the environment variable `MSBUILDDISABLENODEREUSE` is `1`: `$env:MSBUILDDISABLENODEREUSE = '1'; C-Build -MaxCpuCount 4` builds with 4 nodes, which end with the build. C-Test runs 8 test assemblies at once by default, which is no slower than more. `dev_docs/msbuild-node-counts-of-builds-and-test-runs.md` has the measurements.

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
  - `-ShowOutput` - Also show what each test that passed wrote to its test output, xUnit's `ITestOutputHelper`, such as a performance test's measurements: `dotnet test` shows only a failed test's. Meant for a run with `-Filter`
  - When a test process crashes, such as by `Environment.FailFast`, the console shows only `[FATAL ERROR] Xunit.Sdk.TestPipelineException`: C-Test then shows, after the failed tests, what that test assembly's run wrote to standard output, which says why, with its middle cut when it is long, and where its TRX file is
  - `-Iterations <n>` - Run suite multiple times and show summary
  - `-Combinations <combination>, ...` - Run on these combinations of pluggable components instead of those in `src/TestUsingPluggableComponentCombinations`, such as `'PgSql:Microsoft:NamedPipes'`. Writes them into each test project's copy of the file after the build, and restores every copy to exactly what it was once the run is over, also when it fails or is interrupted; the file itself is never changed. Works with `-NoBuild`. Also puts them on the `dotnet test` command line, as the MSBuild property `CompzeCombinations`, which nothing reads, so that a list of processes shows them
  - `-Filter <filter>` - Run only the tests that match, passed to `dotnet test --filter`, such as `"FullyQualifiedName~CQRS.TaggregateStores"`. A filter that matches no test fails the run. Starts the test hosts of only the test projects whose built assemblies hold a class and method whose names, as `<class>.<method>`, the filter can match, through a solution filter of them alone; a nested class is joined to the class it is nested in with a `+`
  - `-WhatIf` - Preview what would be deleted by git clean (with `-FullGitReset`)

- **Database measurements** — `C-Measure-CompzeOnThreadripper` compares prebuilt Compze checkouts in interleaved rounds. Its help shows how to prepare the checkouts and read the results.
- **DbPool service** — `compze-dbpool-service status` shows which databases the installed service lends. DbPool maintains its service tools. [Compze.DbPool.Service](https://www.nuget.org/packages/Compze.DbPool.Service)

### The across-machines lab

Trying Compze's endpoints across machines: the lab machine is a Hyper-V virtual machine, in `C:\CompzeVMLab`, and the lab program (`test/Compze.Tests.AcrossMachines.Lab`) hosts an endpoint over TCP in it and converses with that endpoint from the host: the machine whose Hyper-V runs the lab machine. The commands need membership of the Hyper-V Administrators group.

The lab machine and its host share a network of their own, the same on every host: the Hyper-V switch `Lab NAT`, an Internal switch whose subnet, 10.77.42.0/24, the host translates to its own network, so that the lab machine reaches the internet through it. The host is 10.77.42.1 there. Nothing hands addresses out on it, so the lab machine keeps the address reserved for it, 10.77.42.10, in its own Windows: `C-VM-CreateLabMachine` sets it. The host's firewall lets in whatever comes from the subnet, through the rule "Lab NAT guests may reach this computer".

The switch, the translation and the firewall rule are set up once for each host, from an elevated process, and stay as they are when the host restarts: `dev_docs/hyperv-nat-network.md` says how. No `C-VM-*` command makes them: how far its virtual machines may reach into a computer is its owner's decision. `C-VM-TestLabNetwork` tells whether the lab machine and the host reach each other. (Until 2026-12-02 the lab machine was on Hyper-V's Default Switch, whose subnet and network adapter Windows makes anew each time the host starts: the host's firewall rule named that adapter, and held until the next restart.)

#### The lab machine on another machine's Hyper-V

The development machine's `C:\CompzeVMLab\hyper-v-host.json` selects threadripper as the Hyper-V host. `ComputerName` holds its address and `CredentialFile` holds the absolute path to `%LOCALAPPDATA%\CompzeVMLab\threadripper-credential.xml`. Save that Hyper-V administrator credential with `Export-Clixml` on the development machine as the Windows user who runs the lab commands.

Each `C-VM-*` command copies the files it reads to `C:\CompzeVMLab\hyper-v-host-scripts\<worktree>` on the configured host, then runs there in PowerShell 7 over WinRM. Both sides of a conversation run there, so only that host can reach the endpoint address the command returns. Without a host configuration, or with `-OnThisMachine`, commands use the local Hyper-V host. The development machine has an existing lab machine. Creating another there requires a local source VM.

Host prerequisites

- **WinRM** (`Enable-PSRemoting`, its network profile Private), its address in this computer's WinRM `TrustedHosts`, and its `C$` share reachable from here.
- **PowerShell 7 and the .NET runtime the projects target.**
- **This computer's Hyper-V guardian certificates**, imported into its `Shielded VM Local Certificates` store: the source machine's virtual TPM is sealed to them, and so is the lab machine's.
- **Compze's source VM and its guest credential.** On threadripper, Hyper-V stores `Compze-LabSource-Win11-24H2` under `C:\CompzeVMLab\source-machine`. Its `24H2-baseline` checkpoint contains a shut-down guest. `C:\CompzeVMLab\source-guest-credential.json` holds the credential for that guest.
- **Its own lab machine,** made there by `C-VM-CreateLabMachine`, and its own `Lab NAT` network, set up as above.

#### Saving the source guest credential

When provisioning a source VM, run this in PowerShell 7 on its Hyper-V host and enter the guest account at the prompt. The JSON stores the account in plain text and encrypts the UTF-8 password with the host's DPAPI machine key. WinRM can then use it after a host restart, before anyone signs in. Anyone who can read the file on that host can decrypt it.

```powershell
$guest = Get-Credential -Message 'Account in the source VM'
$encrypted = [Security.Cryptography.ProtectedData]::Protect(
    [Text.Encoding]::UTF8.GetBytes($guest.GetNetworkCredential().Password),
    $null, [Security.Cryptography.DataProtectionScope]::LocalMachine)
@{
    UserName = $guest.UserName
    PasswordEncryptedForThisMachine = [Convert]::ToBase64String($encrypted)
} | ConvertTo-Json | Set-Content -LiteralPath 'C:\CompzeVMLab\source-guest-credential.json'
```

#### Lab commands

- **C-VM-CreateLabMachine** - Clones the source checkpoint, copies its guest credential to `C:\CompzeVMLab\guest-credential.json` and prepares the clone's Windows (computer name, automatic updates disabled, lab network address, firewall and the host's .NET runtime without ASP.NET Core). It then takes the lab machine's own `baseline` checkpoint. Creation takes a few minutes.
  - `-SourceMachine`, `-SourceCheckpoint`, `-SourceGuestCredentialPath` select a different source VM, checkpoint or credential on the Hyper-V host.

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

- **C-SimulateRelease** - Packs with real versions and runs the release's checks, as Create Releases runs them before publishing (`.github/scripts/Invoke-ReleaseChecks.ps1`): which packages are new, their changelog entries and their dependencies; it shows each new package's release notes
  - `-NoBuild`, `-NoPack`, `-NoSummary`
  - Refuses a changelog section that misstates the dependency floors its version raises across a minor version or the exact-version dependencies it changes, and prints the line to write (`.github/scripts/lib/DependencyFloors.ps1` and `ExactVersionDependencies.ps1` say why)
  - Refuses, before anything else, while a Create Releases run hasn't finished publishing, as C-Prepare-Release and the release itself do
  - Refuses, before packing, a package the release doesn't release whose shipped files changed since its release tag, unless the changes are acknowledged, or whose shipped dependencies changed since then, as C-Prepare-Release does; the Create Releases workflow refuses it too
  - The real release is the Create Releases workflow (`.github/workflows/publish-nuget.yml`), run by hand only after a CI run that covers the commit has passed: see `.claude/rules/02-universal-compze/100-releasing.md`

- **C-Clear-NuGetCache** - Removes this repository's packages from Compze's restore folder (`~/.nuget/compze-packages` by default). Use it before restoring a focused solution when a local pack reused a version. Ordinary C-Pack gives each build a timestamped version.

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
