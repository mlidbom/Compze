# The utilities in a repository of their own: what couples them to Compze, and a proposed split

> **Where the move stands, 2026-12-05:** every utility has moved. Contracts, Unit, Underscore, the xUnit family, Must and
> the Threading family are in mlidbom/Compze.Utilities with their history, and released from there (Contracts 0.7.3, Unit
> and Underscore 0.6.1-beta, the xUnit family 0.13.0-beta, Must 0.13.0-alpha, the Threading family 0.19.0-alpha). Compze
> takes them as packages: its shipped packages at the versions they already depended on (Contracts 0.7.2, Unit and
> Underscore 0.6.0-beta), the rest at the newest. The Threading family is the exception: every Compze project takes it at
> its packages' versions (Threading 0.17.0-alpha, Threading.Interprocess 0.18.0-alpha, Threading.Testing 0.9.2-alpha). Steps
> 2 and 3, and step 4's SystemCE copies, were done in the new repository, not in Compze. The as-built record is in
> `dev_docs/strategic/library-extraction-plan.md`; this mapping is kept as the analysis the move followed.

**The release drag Magnus wants gone is one InternalsVisibleTo grant, and removing it needs no move.** Compze.Threading
grants its internals to Compze.Internals.SystemCE, which uses exactly five internal constructors, all in `caf()`. Through
the exact-version pins that grant implies, every Threading release releases 35 packages. Moving `caf()` into Threading,
public, as Magnus decided, makes a Threading release two packages: Threading and Threading.Interprocess. It is step 1, in
Compze, and pays off at once, whatever happens to the repositories after.

**The move itself then buys a small repository with a six-minute suite of its own, at a modest cost.** In the last 60
days, 128 commits changed the utilities' C# code: 77 changed nothing else, 9 changed SystemCE or DbPool besides, and 42
changed the rest of Compze code too. Of those 42, 12 were a utility change with Compze's shipped callers changed alongside
it: those are what would become two-repository changes (release the utility, then upgrade Compze). The other 30 were
repository-wide sweeps, code moving between the two, and Compze's tests adapting.

**Proposed:** one repository, `mlidbom/Compze.Utilities`, holding all ten packages under their names of today, released
in six release-families. The light ones move first (Contracts, Unit, Underscore and the xUnit family), the Threading
family and Must last. Five steps, comparable in size to DbPool's move, the most of it in step 4: Threading's
specifications get a test harness of their own.

Terms used here:

- **The utilities:** the ten packages of the solution folder Utilities: Compze.Contracts, Compze.Must, Compze.Threading,
  Compze.Threading.Interprocess, Compze.Threading.Testing, Compze.Underscore, Compze.Unit, Compze.xUnit, Compze.xUnitBDD
  and Compze.xUnitMatrix. Their names below drop the `Compze.` prefix.
- **Compze code:** every other sproj in Compze's repository.
- **release-family:** packages released together, at one version, under one tag, with one changelog, as DbPool's seven
  are. **The Threading family** is Threading, Threading.Interprocess and Threading.Testing; **the xUnit family** is
  xUnit, xUnitBDD and xUnitMatrix.

Magnus's decisions so far, on topic `5fcc183f7e254f758985e508e6e7a36a`: the utilities move to a repository of their own;
Compze.Internals.SystemCE stays in Compze, and the utilities take copies of the helpers they use; `caf()` moves into
Threading and becomes public, and Threading's 1.0 waits until `caf()` is ready; the light ones first, Threading last.

Measured at `db3c65f14` (2026-12-05), from the source, the project files, git history and release tags, and from the
metadata of the compiled assemblies, read with a small System.Reflection.Metadata program that lists every type and member
one assembly references in another and marks those not public. Royder's `find_usages` gave the source locations. Test
times are from a full run on threadripper on 2026-12-04, kept in TRX files. No tests were run for this.

**Done since, on the branch `cut-release-drag`:** step 1, `caf()` public in Threading, so a Threading release releases
Threading and Threading.Interprocess, 2 packages instead of 35; SystemCE's grants removed, `DurableResource` and
`DurableResourcesOfTransactions` made public in SystemCE, so a SystemCE release releases SystemCE alone, 1 package instead
of 33; and the first three items under "Noticed on the way", the dead flex references, 34 in all, included. The program
that read the assemblies is the DevScripts command `C-Get-AssemblyUses` now, which matches overloads by signature.

## Per utility

### Dependencies, and who in Compze uses each

Shipped dependencies, as each sproj declares them. "Compze's users" counts the sprojs outside the utilities that
reference it directly: shipped libraries (`src/`), test sprojs (`test/`), and the samples and release tooling.

| Package | Version | Compze dependencies | External dependencies | Compze's users: shipped / test / other |
|---|---|---|---|---|
| Contracts | 0.7.2 | none | none (netstandard2.0) | 19 / 7 / 5 |
| Unit | 0.6.0-beta | none | none (netstandard2.0) | 3 / 0 / 0 (every sproj through Underscore) |
| Underscore | 0.6.0-beta | Unit | none (netstandard2.0) | 14 / 8 / 1 |
| Must | 0.12.0-alpha | Contracts, Underscore, Unit, Threading, **SystemCE** | Newtonsoft.Json, DiffPlex | 0 / 18 / 3 |
| Threading | 0.16.3-alpha | Contracts, Underscore | none | 16 / 9 / 4 |
| Threading.Interprocess | 0.17.0-alpha | Contracts, Threading, **SystemCE** | none | 5 / 0 / 0 |
| Threading.Testing | 0.9.1-alpha | Contracts, Underscore, Threading, **SystemCE**, **Internals.Logging** | none | 0 / 8 / 0 |
| xUnit | 0.3.0-alpha | none | xunit.v3.extensibility.core [4.0.3, 5) | only xUnitBDD and xUnitMatrix |
| xUnitBDD | 0.8.0-beta | xUnit | xunit.v3.extensibility.core | 0 / 15 / 2 |
| xUnitMatrix | 0.12.4-beta | xUnit, Contracts, Underscore, **SystemCE** | xunit.v3.extensibility.core | 0 / 3 / 0 |

- **What crosses into Compze is in bold:** SystemCE in four packages, Internals.Logging in one. Nothing else.
- **xUnitMatrix declares Contracts and Underscore, and its compiled code uses neither.** It does use Threading, which it
  never declares: SystemCE brings it, and xUnitMatrix uses Threading's public `LazyCE<T>`.
- **Must depends on Threading** for one `IMonitor` (`MustSerialization`, guarding rule registration) and one `caf()`. So
  Must can move only with or after Threading.
- **Outside Compze,** MachineStalls, Mavalonia and ClaudeSymbolLinker use only utilities of Compze's packages; Deskmancer,
  JAStudio and the tooling in `~/.claude` use utilities and Compze's frameworks both; DbPool uses Threading,
  Threading.Interprocess, and in its specifications Must, xUnitBDD, xUnitMatrix and Threading.Testing.

### InternalsVisibleTo, and which internal members cross

No Compze code grants its internals to a utility. The utilities' grants:

| Grant | Internal members used | After the move |
|---|---|---|
| Threading → Internals.SystemCE | The constructors of `TaskAwaitableResumingOnTheThreadPool`, `TaskAwaitableResumingOnTheThreadPool<T>`, `ValueTaskAwaitableResumingOnTheThreadPool`, `ValueTaskAwaitableResumingOnTheThreadPool<T>` and `AsyncDisposableResumingOnTheThreadPool`: five, all in `ConfigureAwaitCE.cs`, SystemCE's `caf()`. | **The only grant that crosses the boundary.** Gone with step 1. |
| Threading → Threading.Interprocess | `StartedWait` (3 files), `AwaitableShared<T>`, `Shared<T>`, `TakeLockTimeoutException`'s constructor, `SetBlockingThreadsDisposeStackTrace` and `WhileRestoringCallerLocks`, Threading's own internal `TimeSpanCE.Min`. | Stays, within the Threading family: Interprocess keeps its exact pin on Threading. |
| Threading, Threading.Interprocess → Threading.InternalSpecifications | Specifications. | Moves along. |
| xUnit → xUnitBDD, xUnitMatrix | `ConstructorArgumentForwardingTestCase`'s constructor; `TestCaseDetails` (xUnitBDD only). | Stays, within the xUnit family. |

**Why that one grant costs 35 packages:** a package that uses another's internals requires its exact version
(`Directory.Build.targets`, `CompzeRequireExactVersionsOfTheDependenciesWhoseInternalsThisPackageUses`), and C-Prepare-Release
prepares every package that uses the internals of one it releases, and so on. Threading → SystemCE → Sql.Common and the
memory image store → the SQL layers of Sql, DocumentDb, Tessaging, TeventStore, type interning and the memory image store,
and the Sql testing packages: 35 in all, counted from the grants. Without the SystemCE grant: Threading and
Threading.Interprocess. Threading released 13 times in the last 60 days.

### Churn in the last 60 days

1,771 commits, no merges, by path. "Alone" is a commit that changed this utility and nothing else but repository-wide
files (build files, CI, documents). The first number counts any file; the second counts C# files only, on both sides, which
leaves out release bookkeeping (versions, changelogs) and documents.

| Utility | Commits | Alone | With other utilities only | With SystemCE, no other Compze code | With DbPool, no other Compze code | With the rest of Compze code |
|---|---:|---:|---:|---:|---:|---:|
| Contracts | 8 / 4 | 3 / 3 | 0 / 0 | 2 / 1 | 0 / 0 | 3 / 0 |
| Must | 40 / 27 | 19 / 16 | 1 / 1 | 3 / 2 | 0 / 0 | 17 / 8 |
| Underscore | 4 / 1 | 0 / 0 | 1 / 1 | 0 / 0 | 0 / 0 | 3 / 0 |
| Unit | 4 / 1 | 0 / 0 | 1 / 1 | 0 / 0 | 0 / 0 | 3 / 0 |
| xUnit family | 18 / 8 | 6 / 3 | 0 / 0 | 1 / 1 | 0 / 0 | 11 / 4 |
| Threading | 101 / 85 | 26 / 24 | 17 / 20 | 7 / 5 | 3 / 3 | 48 / 33 |
| Threading.Interprocess | 68 / 42 | 12 / 9 | 13 / 16 | 1 / 0 | 3 / 2 | 39 / 15 |
| Threading.Testing | 23 / 13 | 1 / 1 | 3 / 3 | 0 / 0 | 0 / 0 | 19 / 9 |
| **Any utility** | **168 / 128** | **85 / 77** (utilities only) | | **10 / 6** | **4 / 3** | **69 / 42** |

- **The release-families are nearly independent of each other:** of the 77 C# commits that changed utilities only, 2
  spanned two release-families (Underscore with Unit, Must with Threading). Threading's "with other utilities" commits are
  with Threading.Interprocess and Threading.Testing, its own family.
- **What the 42 C# commits with the rest of Compze code were,** from their subjects and files (commit lists at the end):
  - **12: a utility change with Compze's shipped callers changed alongside it.** Interprocess identity as a file,
    process lock ownership, interprocess state on a failed reader, `RunOnceAsync` removed, `caf(ConfigureAwaitOptions)`,
    async condition waits, the memory image store's catch-up. **These would become two-repository changes:** release the
    utility, then upgrade Compze.
  - **12: Compze's test side only:** its test harness, benchmarks and code policies, or its tests adapting to a
    Threading.Testing or Must change. After the move, Compze adapts these as it upgrades.
  - **10: repository-wide sweeps:** analyzer warnings (VSTHRD002, VSTHRD200, CA1307), the .NET 11 SDK, xUnit 4.0.3,
    tagged comments out of doc comments. After the move, one commit in each repository, in no order.
  - **5: code moving between a utility and Compze or DbPool:** `IInterprocessObject` into Threading.Interprocess,
    `LazyCE` into Threading, `IProcessSemaphore` out of Threading.Interprocess, DbPool's own `caf()` and leak reporting.
  - **3: SystemCE changes whose specifications live in Threading.Specifications** (async locks, cancellation of lock
    acquisition, a transaction's connection). Compze code alone once those specifications move to SystemCE's tests.
- **Releases in the 60 days,** by tag: Threading 13, Threading.Interprocess 21, Must 11, Threading.Testing 7,
  xUnitMatrix 7, xUnitBDD 3, xUnit 2, Contracts 1, Underscore 0, Unit 0. Entries marked breaking in their changelogs:
  Threading 7, Threading.Interprocess 8, Threading.Testing 3, Must 3, the rest 0.

### Tests and their run time

From the full run on threadripper, 2026-12-04, with the whole suite running alongside. Wall time per test assembly.

| Test sproj | Tests | Wall seconds | Compze code it uses |
|---|---:|---:|---|
| Threading.Specifications | 1,065 | 364.8 | Tests.Infrastructure (`UniversalTestBase`, `SpecificationTaskCE`, `IntentionalSpecificationException`, `EveryThreadPoolThreadHeld`, `ExplicitTestInAChildProcess`, `ManagedAllocation`), Internals.Testing (`TimeAsserter`, `StopwatchCE`), SystemCE, and specifications of SystemCE's own async locks |
| Must.Specifications | 356 | 14.2 | SystemCE (`DateTimeCE.ParseInvariant`, `Through`), Abstractions (`EntityId`, in 2 files) |
| Threading.Testing.Specifications | 92 | 8.3 | Tests.Infrastructure (`UniversalTestBase`, `SpecificationTaskCE`, `IntentionalSpecificationException`, `TaskTimeoutDiagnosticsCE`), SystemCE |
| Threading.InternalSpecifications | 29 | 7.5 | Tests.Infrastructure (`UniversalTestBase`), SystemCE (`TimeSpanCE.Seconds`) |
| Contracts.Specifications | 302 | 5.0 | Internals.Testing (`TimeAsserter`, `TestEnv.EnvMultiply`), SystemCE (`TimeSpanCE.Milliseconds`) |
| Threading.Tests | 9 | 5.0 | Tests.Infrastructure (`UniversalTestBase`), SystemCE |
| xUnitMatrix.Tests | 289 | 4.0 | none (an unused global using of SystemCE) |
| Unit.Specifications | 30 | 3.4 | none (unused global usings of SystemCE) |
| Underscore.Specifications | 12 | 3.4 | none (unused global usings of SystemCE) |
| xUnitBDD.Tests | 9 | 3.3 | none |

- **2,193 tests, about six minutes,** set by Threading.Specifications, whose tests run one after another: its summed test
  time, 398 s, is more than its wall time. Its slowest tests are interprocess objects and cancellation races, 3 to 9 s each.
- **Every utility's specifications use Must and xUnitBDD.** Until Must moves, those of the light ones take Must from the
  feed, as DbPool's do.
- **Compze.Tests.Benchmarks** holds three benchmark classes of Threading (`CafBenchmarks`, `LazyCEBenchmarks`,
  `MonitorBenchmarks`), which move with it.
- **Compze.Tests.CodePolicies** scans the utilities too. The generic policies go along as copies: the two
  InternalsVisibleTo policies, `NamespaceVisibilityPolicy`, `PrivateNamespaceIsolationPolicy`, `AwaitThroughCafPolicy`,
  `SynchronousWaitsThatMissCancellationsPolicy` and `AssemblyScanCoveragePolicy`, some 700 lines with their infrastructure.
  DbPool left them behind; the utilities are public libraries on their way to 1.0, which those policies guard.

### The SystemCE and Internals.Logging helpers each one uses

From the compiled assemblies: every member referenced. These are what each copies, as plain code in its `_private`.

| Package | Uses | Copy |
|---|---|---|
| Must | `caf`; `EnumCE.IsValid`; `ExpressionUtil.ExtractFinalMemberInfo`; `ObjectCE.Repeat`; `TypeCE.ClassInheritanceChain`, `GetFullNameCompilable`, `ImplementsGenericInterface`, `Methods`; `TypeMethods.HasMeaningfulToStringOverride`; `TypeTExtensions.DeclaredType`; `Type<T>.Operators` (the six comparison operators); `StringCE.ContainsOrdinal`, `EndsWithOrdinal`, `StartsWithOrdinal`, `ReplaceOrdinal`, `Join`, `RemoveLinesWhere`; `StringIndenter.Indent`, `JoinLines`; `StringBuilderCE.AppendInvariant` with its interpolated string handler | About 25 members, 250–350 lines. `caf` from Threading after step 1. |
| Threading.Interprocess | `caf` | Nothing: Threading's own `caf` after step 1. |
| Threading.Testing | `caf`; `TaskCE.RunAsync`, `RunOnDedicatedThreadAsync`; `ThreadPoolCE.DescribeState`; `TransactionInterceptorExtensions.FailOnPrepare`; Internals.Logging's `this.Log().Info`, five lines in `IThreadGate` | `RunAsync`, `RunOnDedicatedThreadAsync`, `DescribeState`: about 60 lines. The log lines go. `FailOnPrepare` rests on SystemCE's volatile transaction participant, about 100 lines: rather than copy it, `IThreadGate.FailTransactionOnPreparePostPassThrough` leaves Threading.Testing, and its callers, in three of Compze's integration test files and one Threading specification, write `SetPostPassThroughAction(_ => Transaction.Current.FailOnPrepare(exception))`. A public member removed, in an alpha package. |
| xUnitMatrix | `caf`; `EnumerableCE.OfTypes`; `CartesianProductGenerator.CartesianProduct`; `StringCE.IsNullEmptyOrWhiteSpace`, `ReplaceOrdinal`; Threading's `LazyCE<T>`, through SystemCE | About 70 lines. The BCL's `Lazy<T>` in place of `LazyCE<T>`, and `ConfigureAwait(false)`, exempt from `AwaitThroughCafPolicy` as Unit and Underscore are: the xUnit family then depends on xunit alone, which a test-framework extension should. |
| Contracts, Unit, Underscore, Threading, xUnit, xUnitBDD | nothing | |

The specifications use more, all listed in the table of tests above; the harness of step 4 replaces them.

## The proposed split

**One repository, `mlidbom/Compze.Utilities` at `C:\Dev\Compze.Utilities`, with the ten packages under their names of
today, released in six release-families:** the Threading family, the xUnit family, Must, Contracts, Underscore and Unit.

- **One repository, not one per family:** Threading uses Contracts, Underscore and Unit, and Must uses Threading.
  Repositories per family would chain releases through each other for what is one commit today, and each costs its own CI,
  publishing, rules, code policies and nuget.org Trusted Publishing policy.
- **Release-families, not one version for all ten as DbPool has:** Contracts is at 0.7.2, no prerelease label; Unit and
  Underscore are beta; Threading's 1.0 waits for `caf()`. One version would give all ten Threading's label and release all
  ten for any change. The families still allow DbPool's tag-push publishing, one tag prefix per family, such as
  `Compze.Threading/v0.18.0-alpha`; a family's first release takes a version above each of its packages' current ones.
  The release-families match the internals: the only grants left are within the Threading family and within the xUnit
  family. Only 2 of 77 utility-only commits spanned two families.
- **Within the repository, a family references another by project.** The publish workflow then has to refuse a release
  whose packages depend on a version of another family that no feed serves yet.
- **The name:** Compze's focused solution `Compze.Utilities.slnx` holds SystemCE, Logging and dependency injection, not
  the utilities. It wants renaming either way.

### DbPool after the split

- **Today:** DbPool's shipped code uses Threading 0.16.3 and Threading.Interprocess 0.17.0, by their public APIs, and
  through Threading.Interprocess it still brings SystemCE. It keeps a copy of `caf()` and of Threading's awaitables
  (`Compze.DbPool._internal.Tasks`), because Threading's `caf()` is internal.
- **After step 1:** it deletes its copy and uses Threading's `caf()`.
- **After step 4:** Threading.Interprocess no longer depends on SystemCE, so DbPool's whole dependency closure is in the
  utilities' repository: Threading, Threading.Interprocess, Contracts, Underscore and Unit shipped, and Must, xUnitBDD,
  xUnitMatrix and Threading.Testing in its specifications. Compze is no longer upstream of DbPool at all.

### The constraint on breaking changes

**A utility release must not break the newest published Compze and DbPool packages, so a breaking change to an API they
use ships in two releases.** Consumers such as JAStudio, Deskmancer and the tooling run Compze's packages beside the
utilities' newest release, and Compze's dependency versions have no upper bound. Inside Compze this is
`PostReleaseBindingCheck`'s job today: it fails a release whose packages the published ones no longer bind against. The
utilities' repository needs the same check against every `Compze.*` package on the feeds, as a copy or as a shared tool.
With it:

1. The utility adds the new API beside the old one, and releases.
2. Compze, and DbPool where it uses the API, release against the new one.
3. The utility removes the old API.

- **Compze's own tests add an order:** they run DbPool's packages beside the Threading Compze has chosen. So a breaking
  change to an API DbPool uses reaches Compze's tests only after DbPool has released against it, unless the old API is
  kept: utilities, then DbPool, then Compze.
- **How often:** 21 changelog entries marked breaking in 60 days. The 6 in Threading.Testing and Must concern tests only,
  which pin a version and adapt as they upgrade. The 15 in Threading and Threading.Interprocess are the candidates for the
  two-release path, where Compze's or DbPool's shipped code used what changed.
- **Inside the utilities' repository** nothing changes: Must and Threading build from the same source.

## The steps, in order

Each leaves both builds green and ships on its own. Steps 1, 2 and 4 happen in Compze; 3 and 5 move files. DbPool's plan,
estimated at 7–12 developer-days, went from its inventory commit to its move commit in about ten and a half hours of aigent
work, some of it prepared before. This one has no protocol to replace, DbPool's largest step, but two moves instead of one.

1. **`caf()` into Threading, public (small).** Threading's own `ConfigureAwaitCE`, now in `Compze.Threading.Tasks._private`,
   becomes public in `Compze.Threading.Tasks`; SystemCE's goes; Compze code imports the new namespace, a global using
   per sproj for its nearly 1,000 calls in some 200 files; Threading's grant to SystemCE goes. Threading.Interprocess, Must,
   Threading.Testing and xUnitMatrix use Threading's `caf()`. The release is the last that takes 35 packages. Then DbPool
   drops its copy, in a release of its own.
2. **The light ones leave SystemCE (small).** xUnitMatrix copies its four helpers, takes `Lazy<T>` and
   `ConfigureAwait(false)`, and drops its unused Contracts and Underscore references. Contracts.Specifications stops using
   Internals.Testing and SystemCE; the specifications of Unit, Underscore and xUnitMatrix drop their unused global usings.
3. **The repository, with the light ones: Contracts, Unit, Underscore and the xUnit family (medium).**
   - **The repository:** their sprojs with their history, a solution, build files and `nuget.config` after DbPool's; CI,
     and publishing per release-family with the binding check; the shared catalog and Compze's universal rules; the code
     policies. Their specifications take Must from the feed until step 5.
   - **Compze:** 77 of its 140 flex references to the utilities, in Contracts 31 sprojs, Underscore 23, Unit 3, xUnitBDD
     17 and xUnitMatrix 3, become package references at one pinned version each, set in one place, such as central package
     management; the sprojs leave Compze's solutions, NCrunch solutions, CI lists and release tooling.
   - **Magnus:** a nuget.org Trusted Publishing policy for the new repository's publish workflow, before its first release.
4. **The Threading family and Must leave Compze's code (medium to large, the largest step).**
   - **Shipped code:** Must copies its 25 or so helpers; Threading.Testing copies three, drops its log lines and
     `FailTransactionOnPreparePostPassThrough`, and so its Internals.Logging dependency.
   - **A test harness of their own:** `UniversalTestBase`, `SpecificationTaskCE`, `IntentionalSpecificationException`,
     `ManagedAllocation`, `TaskTimeoutDiagnosticsCE`, `ExplicitTestInAChildProcess`, `EveryThreadPoolThreadHeld`,
     `TimeAsserter` with `StopwatchCE` and `EnvMultiply`: some 800 lines. DbPool's harness already holds copies of most of
     them, so this would be the third copy. Better: `EveryThreadPoolThreadHeld` becomes public in Threading.Testing, as
     DbPool's plan already asked, and Compze and DbPool take it from there.
   - **Specifications that aren't Threading's:** the four files specifying SystemCE's async locks move to
     Compze.Internals.SystemCE.Tests; Must.Specifications stops using `EntityId`.
   - **Benchmarks:** Threading's three move to a benchmarks sproj of the utilities' repository in step 5.
5. **The Threading family and Must move (medium).** As step 3. Compze's other 63 flex references, to Threading 29 sprojs,
   Threading.Interprocess 5, Threading.Testing 8 and Must 21, become pinned package references. DbPool changes no
   reference: it already takes these as packages.

**After step 5,** 20 of Compze's 122 sprojs have left, the 10 utilities and their 10 test sprojs; a Threading change is
verified by a six-minute suite instead of Compze's full run of some 10,000 tests on threadripper and full CI; and Compze
takes a utility release when it chooses, in one commit that bumps a version and adapts its code.

## Noticed on the way, not changed

- **SystemCE's own grants drag 32 packages per SystemCE release,** the same way: to Sql.Common and the memory image store.
  Sql.Common uses two internal members, `DurableResource.ThatCanShareItsTransaction` and
  `DurableResourcesOfTransactions.TakesPart`. SystemCE released 22 times in 60 days. Inside Compze, outside this mapping.
- **Must.Specifications's project file holds a flex reference to `Compze.Core`,** a package that no longer exists, whose
  switch property nothing sets.
- **A file name with a space:** `src/Compze.Threading.Testing/IGatedCodeSection.Implementation .cs`.
- **Threading.Specifications holds specifications of SystemCE's types:** `AsyncLockCE_specification`,
  `ThrowOnReentrancyAsyncLock_specification`, `A_reentrant_async_lock`, `A_throw_on_reentrancy_async_lock`.

## The 42 commits with the rest of Compze code, by kind

- **A utility change with Compze's shipped callers (12):** `ed44dbda6`, `93b338273`, `abbaf7fb7`, `45f77f815`, `d9871e7e5`,
  `d53c251f6`, `96227ac1c`, `bc52d4d03`, `bdb401369`, `ad3f1d57f`, `36c899e16`, `398610c07`.
- **Compze's test side only (12):** `525347838`, `050ad3afc`, `fc2c92eb2`, `b1b613394`, `18073550d`, `b6db943ac`,
  `f1f2c064c`, `8f682f2df`, `f3a6bbe1c`, `af19b36fa`, `ba7cb7891`, `593807c8d`.
- **Repository-wide sweeps (10):** `3f911814e`, `eaa1cd78f`, `e6b1fee0d`, `185a3a0fb`, `7f7bda5a5`, `7e570ce2a`, `7a13f1a51`,
  `457e97bb0`, `669df6b82`, `2b3e724a9`.
- **Code moving between a utility and Compze or DbPool (5):** `4497d815a`, `7d1c2c0b7`, `a2ebe1362`, `bcbd0bce3`, `19be7cdb6`.
- **SystemCE changes specified in Threading.Specifications (3):** `013e3aa4c`, `7648ece5c`, `b0d01f85d`.
