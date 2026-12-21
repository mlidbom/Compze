# Standard terminology in Compze: the term sheet

The record, for the aigents that make the changes, of what Magnus has decided in the pow
[odd-non-standard-terminology-inventory](pow:47a21e47bc624c6fbba522197e9b88a8). It began on the topic
[Finding and correcting strange/odd/non-standard/confusing naming in compze code.](cloyt:topic?id=c30c65eedc7d44f2a61da9a58d8b4b22):
Compze's snames, doc comments, published pages and rules say everyday words where a standard technical term exists, such
as "keep" for store, and many snames are phrases. Client fprojs copy them.

Only what is decided is here. A row was added when Magnus had answered its group, with the date and the topic.

**The work is finished,** on 2026-12-21, with Compze 0.97.0-alpha:

- **Compze's own public API:** 14 groups of renames, all released, in 0.88.0-alpha, 0.90.0-alpha, 0.92.0-alpha and
  0.93.0-alpha.
- **The internals,** "the big renaming drive": eight areas, each a child pow, all on main.
- **The sibling fprojs:** seven groups. Six are released by their heads, and Compze took their packages in four moves,
  0.94.0-alpha to 0.97.0-alpha. Magnus left Compze.DependencyInjection's group as it is.
- **The development commands** and **the mark of the classes of extensions:** on main with 0.96.0-alpha.
- **What others still have of it:** the seven holder classes of Compze.Contracts are decided and wait in
  utilities-head's backlog for the next break of Compze.Contracts.
- **Where the guidance lives now:** the skill `standard-snames-and-terms` in the shared catalog, with every decided
  pair, and for the marks `.claude/rules/path-scoped/csharp-code.md`.

The sections below are the record as the work ran, in the tense they were written in.

## How the work runs

- **Magnus reviews every public rename himself, in groups of about 10,** one topic for each group, listed on
  [Public renames in Compze: how many, and the groups you would review](cloyt:topic?id=5fe16a46440c420d89d43df5fd185919).
  Groups 1 and 2 are the recurring terms and shapes, which settle many rows of the later groups.
- **A group's renames are made on the branch when he gives the go for that group.**
- **What is decided is released, a release for every two or three groups he answers,** by his yes of 2026-12-20 on
  [Release the renames you have decided now, or all at the end?](cloyt:topic?id=79e60309149d44669d1f2c405b0aef1d). The
  plan before that was one release for every public rename. Each release has a list of old and new snames in the
  packages' changelogs, which the client fprojs' aigents replay. The first is Compze 0.88.0-alpha: groups 1, 2 and 3,
  with the reworded pages, doc comments and messages.
- **The public surface goes first:** snames, their doc comments, the pages published on compze.net and exception
  messages.
- **Internals and comments follow,** an area at a time, from a main that has the released public snames. Their snames
  are not put to Magnus. He calls this pass "the big renaming drive", and gave the go for it on 2026-12-20: "go :)".
  Each area has a haigent, a child pow of this one, whose brief says what it changes and what it never changes. Each
  keeps a list of the terms it chose in `dev_docs/DONE/standard-terminology/internals/`, which was under `WIP` while the work ran. They merge to main in small
  merges through compze-head's review, with no version raised. Three areas run at once: the inbox and outbox, the
  memory image state store, and Compze.Teventive with the stores. Endpoints and hosting, and the engine, typermedia,
  transport and administration, start when the inbox and outbox are on main.
- **No ban list.** The texts aigents copy from are reworded, and a shared skill shows what Magnus wants as
  before-and-after pairs: `standard-snames-and-terms`, in the shared catalog at
  `.claude-shared/skills/standard-snames-and-terms/SKILL.md` since 2026-12-20, on his go on
  [Naming skill, first version: into the shared catalog now?](cloyt:topic?id=c5d9e7323adc4737b298342756518f1c). The
  catalog's naming rule points to it. Each group that he answers adds its pairs there: pull the catalog, edit, commit
  in it, push. Its first design is on
  [A shared skill for standard naming: before and after, and what to avoid](cloyt:topic?id=a58a7ef619434b4e9eee1f428ad8bc92).
- **Stored spellings** are on
  [Stored spellings: what a rename in Compze must not change, and what we do about them](cloyt:topic?id=bdd32bae16bb4faf8e872d453df978be)
  and its three topics: see "Stored spellings" below.
- **Which internals follow a public rename at once:** the internal class that implements a renamed public type under the
  same sname, such as `KnownPeers` for `IKnownPeers`. Every other internal sname, parameter and local waits for the
  internals pass.
- **Texts that follow a public rename at once:** the doc comments of the renamed symbols, the published pages and package
  READMEs that describe them, the live documents in `dev_docs` that mention them, and a changelog entry per package,
  `src/<PackageId>/changelog-entries/standard-terminology-renames.md`, that lists each old and new sname for consumers.
  Released changelog sections, documents under `DONE` and memories stay as history.
- **A `review-naming:` comment on a sname Magnus has now decided is deleted.**

## Terms: one for each concept

Decided 2026-12-20 on [Public renames, group 1: the recurring terms](cloyt:topic?id=c4347ace98614e8da4edec174ef66391).

| Concept | The one term | Words that go |
|---|---|---|
| One run of a tessage's handler by the inbox | **attempt**, and the sname says what is attempted: a handling attempt. `FailedHandlingAttempts`, `ITessageHandlingAttemptFailed`, `ITommandHandlingAttempt` | try, tries. Magnus: "There is no such thing as trying a tessage. There is such a thing as trying to handle a tessage". He first chose "try", then "attempt", the same day |
| One process wants the endpoint, or a lock, from the process that has it | **request**: `OnHandoverRequested` | ask, asked, an ask |
| How long a send, or a wait for readiness, waits for a handler to become available | **timeout**: `HandlerAvailabilityTimeout` | patience |
| Write to a database or a file | **store**, and **persist** where the subject is itself a store | keep, keeps, kept |
| An endpoint has received another endpoint's advertisement at least once | **discovered** | met, meet |
| The peers an endpoint knows from earlier contact, connected or not | **known peers**: `IKnownPeers`, `KnownPeer` | remembered, peer memory |
| No tessage is being delivered, handled or observed | **no tessages in flight**: `AwaitNoTessagesInFlightAsync` | at rest |
| The retry policy stops retrying, and the tessage is marked failed | **give up**, which stays | |
| A process becomes the one process that runs the endpoint | **claim**, which stays | |
| Acquire a lock | **take**, which stays, for a lock or a snapshot only | take, for anything else |

In doc comments and documents, with no public sname of their own:

| Today | Standard |
|---|---|
| answers, "what a tuery answers" | returns, the tuery's result |
| is told, tells of | is notified, announces |
| refuses | rejects |
| holds up | blocks |
| holding no thread | without blocking a thread |

### How the prose was reworded

Done in the published pages, the packages' READMEs, the doc comments of every file outside the `_internal` and
`_private` namespaces, and the exception, log and analyzer messages, with the specifications that assert on a message's
text. The internals pass follows the same table.

Also done, 2026-12-20: Compze's own rules under `.claude/rules` and its skills `releasing-compze-packages` and
`diagnosing-ci-flakiness`. Under way, each by a haigent of the renaming drive: the pages' example code and the samples
([renaming-drive-examples-samples-tests](pow:04dba2159f67a6487099a8c0787cef41)), `DevScripts` and the CI scripts
([renaming-drive-scripts](pow:8241ee0cfcea5b28be9934088beff454)), whose command snames and parameters come to Magnus as
a group of their own, and the live documents under `dev_docs`, `src/*/dev_docs` and `src/TODO`
([renaming-drive-documents](pow:6fab289f25c11e0e311ebcf0e50e0ffb)).

Main is merged into the branch at Compze 0.86.0-alpha, 2026-12-20. What it added for consumers to read follows the
table too: the pages "Serialized data versions" and "Migrating a domain database", Compze.Serialization.Testing's doc
comments, README and messages, and the migrations' messages. It added no public type or member. Each later merge of
main is read the same way: the lines it added to pages, READMEs, public doc comments and messages.

| Today | Standard | Example after |
|---|---|---|
| keeps, of data in a database or a file | stores | "The publishing endpoint stores the schedule in its durable inbox" |
| a store keeps a class, a taggregate or data | persists, never "the store stores" | "the taggregate classes a store persists", "The tevent store persists what happened" |
| a store kept in files, kept in tables | a store with its storage in files, in tables | "In a store with its storage in tables" |
| keeps, of a lock or a reference in memory | holds | "A stopped endpoint holds the lock until then" |
| keeps, of what stays the same through a change | retains, preserves | "A type renamed retains its type id", "preserves the order" |
| keeps, of a read model or a connection | maintains | "an endpoint that maintains a read model of orders" |
| keeps X from doing Y | prevents X from doing Y | "prevents the host from rethrowing it" |
| version control keeps a file | tracks | |
| kept in a static field | stored in a static field | |
| a try, tries, of a handler's run | a handling attempt, attempts | "marked failed at its first handling attempt" |
| tried again | retried | "the tessage is retried" |
| untried, of a tessage in an offline partition | unhandled, and the endpoint holds it | "holds its tessages, unhandled, until it is back online" |
| answers, of a method or a tuery | returns, its result | "returns `Option.None`" |
| answers, of a peer or a server | responds | "the running process didn't respond" |
| asks, of a process that wants the endpoint | requests | "when another process requests the endpoint" |
| asks, is asked about, of a function | calls, is called for | "The partitioner is called for an at-least-once tommand" |
| asks the database | queries | |
| asks of, as a requirement | requires | "What it requires of a taggregate" |
| tells, hears of, of a tevent or a notice | notifies, is notified of, reports, receives | |
| tells apart | distinguishes | |
| tells, of a value that shows something | indicates, determines | "`MayHaveExecuted` indicates whether" |
| hands, of an argument | passes, supplies | "passes it to the handler" |
| meets, has met, of peers | discovers, has discovered | |
| meeting, of code that finds something | on encountering | |
| peer memory | known peers | "durably stored known peers" |
| patience | timeout, handler-availability timeout | |
| lets go of | releases | |
| keeps to, of a structure or a naming | follows | |
| keeps or gives up its place in the handling order | is ordered, is unordered, since group 7 | "A tevent is unordered only when every handler it runs is" |
| declines, of a partitioner | returns null for, since group 7 | "A tessage the partitioner returns null for is ordered among all the others" |
| the roster, of handlers | the handler map, since group 4 | |
| a file system in memory | an in-memory file system, since group 11 | |

Left as they are:

- **Plain English with no technical term behind it:** "keeps failing", "keeps trying", "keeps serving", "keep alive",
  "the compiler keeps the two apart", "tries to take", and the sentences that define the kinds of tessage: "a tommand
  tells its one handler to do something", "a tuery asks its one handler a question".
- **"Hands over", the verb for handover between processes.** The noun is "handover" since group 3.
- **"At rest" for stored tevents,** which is the standard sense.

### Row 1 in full

| Today | After |
|---|---|
| `Administration.ITessageTryFailed` | `Administration.ITessageHandlingAttemptFailed` |
| `FailedTessage.FailedTries`, and the same member on `ITessageMarkedFailed`, `ITessageTryFailed` and `IFailedTommandAttempt` | `FailedHandlingAttempts` on each |
| `AtLeastOnce.ITommandAttempt` | `AtLeastOnce.ITommandHandlingAttempt` |
| `AtLeastOnce.IFailedTommandAttempt` | `AtLeastOnce.IFailedTommandHandlingAttempt` |
| `AtLeastOnce.TommandAttemptId` | `AtLeastOnce.TommandHandlingAttemptId` |
| `TommandExecutionPolicy.CancelTryAfter` | `TommandExecutionPolicy.CancelHandlingAttemptAfter` |
| `TommandExecutionPolicy.MaximumConcurrentTries` | `TommandExecutionPolicy.MaximumConcurrentHandlingAttempts` |

Posted to Magnus as what his choice gives, for him to object to. Where a type's sname already says "handling attempt",
its members say only "attempt": `ITommandHandlingAttempt.PreviousAttemptWithoutOutcome` keeps its sname. The database
already says "attempt": the table `TommandAttempts` and the column `LastAttemptTime`.

## Shapes

Decided 2026-12-20 on [Public renames, group 2: the recurring shapes](cloyt:topic?id=18f84ea106824c468cb9b413b062d051):
"Go on all these."

| Shape | Decided | The snames he saw, after |
|---|---|---|
| An article or a possessive inside a sname: a, an, the, its, their | **Dropped.** Where that leaves a clause, the sname is rebuilt as a noun or a verb | `IEndpoint.HandOverToSuccessorAsync`, `MemoryImageStateStoreBuilder.StoreInDomainDatabase`, `IFileSystemInMemory.RestartMachine`, `TestingEndpointHost.EnvironmentWithoutEndpointRegistry` |
| A builder's option as a participle or in the third person | **An imperative verb,** as `EndpointBuilder.RegisterComponents` and .NET's `UseSqlServer` | `ExactlyOnceEndpointBuilder.EnableProcessHandover`, `MemoryImageStateStoreBuilder.StoreInJsonFiles`, `MemoryImageStateStoreBuilder.LoadOnThreads`, `TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase` |
| A callback registered with `When…` | **`On…`** | `ExactlyOnceEndpointBuilder.OnClaimed`, `ExactlyOnceEndpointBuilder.OnHandoverRequested` |
| A method that returns something, with a noun phrase or a clause for a sname | **A verb:** `Get…`, or `Find…` when it may find nothing | `InterprocessEndpointRegistry.GetAddressAsync`, `ITaggregateJsonFiles.GetPath`, `ITaggregateJsonFiles.FindTaggregate`, `ITaggregateStoreBulkReader.GetAllReferences` |

What the shapes leave alone, decided with them:

- **A resource's tueries stay nouns,** such as `EndpointAdministration.FailedTessagesOf`: each is a link that a navigator
  follows, not a call that fetches.
- **Factory methods named `From…`** stay, such as `OrderingPartitionId.FromGuid`.
- **`ForTevent`, `ForTommand` and `ForTuery`** on the registrars stay.
- **`TeventStoreTestingExtensions.ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize`**
  stays: its length is its warning.

Only the fourteen snames in the table are renamed with this group. Every other sname of these shapes comes in its own
group, with its new sname for Magnus to see, marked as following from this decision. Parameters come in the groups too.

**An internal member that a renamed member forwards to under the same sname follows at once:**
`ITaggregateStore.GetAllReferences`, `TaggregateClassFiles.FindTaggregate`, `TaggregateJsonFiles.GetPath`,
`FileSystemInMemory.NonThreadSafeFiles.RestartMachine`. `EndpointProcessLock.HandsOverBetweenProcesses`, a boolean of
another meaning, waits for the internals pass.

**A fact named by a renamed member follows at once:** `GetPath_a_class_the_store_does_not_persist_throws_naming_the_class`.

**`ReadOnly` is two words in a sname,** as .NET spells `IReadOnlyList` and `IsReadOnly`. Decided 2026-12-20 on
[Public renames, group 13: tessage type markers and the tevent wrapper](cloyt:topic?id=0af2d2b26df94e4ca2b6fc6ec5aeb822):
"If .NET itself is unable to spell readonly, we do what .NET does".

**A marker interface that speaks in the first person becomes a noun with a participle,** from the same group:
`TessageTypes.ICreateMyOwnResultTuery` is `TessageTypes.IResultCreatingTuery`. The `IMustBeSentTransactionally` family
stays: each states a rule about the tessage type that implements it, and reads as a sentence with the type as its
subject.

## Internal snames Magnus has decided

Internal snames are not put to him. These he was asked about, and they are renamed in the internals pass, which he
calls "the big renaming drive".

| Today | After | Decided |
|---|---|---|
| `Outbox.Forgetting`, in `Outbox.Forgetting.cs`, with its thread "OutboxForgetting" and its storage method `Outbox.ITessageStorage.ForgetWhatNoPredecessorNeedsAsync` | `Outbox.Cleanup`, "the outbox cleanup", the term of outbox implementations such as NServiceBus's. The thread and the storage method follow | 2026-12-20, on compze-head's topic [the outbox forgetting](cloyt:topic?id=9d6158bdb3e34cbd9aa7e2e8bc779d14): "Agreed to the name. It will come along for the ride when we start the big renaming drive" |

## Stored spellings

- **Decided and done, 2026-12-20:** the 58 constants that spell SQL columns are string literals, each with the comment
  `//Not nameof so that code refactoring does not break storage`, and so is the folder of the same-machine endpoint
  registry's files:
  [Stored spellings 1: column spellings become literals, so that a C# rename cannot rename a column](cloyt:topic?id=bada80d7fdfa4bc0be71b33ddd51c227).
  Renaming such a constant no longer changes what is stored. Its literal is never changed with it.
- **Not part of this pow, 2026-12-20:** a specification of Compze's tables and columns and of the JSON it writes for
  itself,
  [Stored spellings 2: a specification that fails when a build changes what Compze stores for itself](cloyt:topic?id=da895802deb3419b8cd32d689bc72da8).
  Magnus asked whether the pow needs it. It doesn't: it is a finding made along the way, tagged `separate-finding`, and
  is done only if he says go there. A topic for a finding that the pow doesn't need gets that tag when it is opened.
- **Settled for this pow, 2026-12-20:**
  [Stored spellings 3: what happens to a JSON key when its property is renamed](cloyt:topic?id=469203e6c1a64c4c96015952be256468).
  Magnus asked why the state of a tommand handling attempt is JSON at all: it is 11 flat values, and nothing records a
  reason. The pow [use-sql-where-a-good-fit-not-json](pow:9beae39da41448dd84c32a41210512d0) makes an inventory of such
  JSON and takes it from there. So this pow renames no property of `AttemptState`, in the `TommandAttempts` table, nor
  of `TommandRunnerOwnership.Ownership`, in the `TommandRunner` table: `AttemptState.FailedTries` keeps its sname here.
  **Lifted 2026-12-20:** Compze 0.89.0-alpha stores both in columns, whose spellings are literals, and nothing serializes
  `AttemptState` any more. Its internal snames are renamed in the renaming drive like any others. What stays: the column
  literals, and the numeric values of `Phase`, which is stored as a number.
  A property of another type that is stored or sent as JSON, should a group bring one, goes to Magnus as its own
  question, with the concrete property first.
- **Compze's own JSON is outside the planned data migration tooling,** by the answer of the aigent that designs it: the
  state of a tommand attempt, the tommand runner's ownership, the commit journal of a memory image state store in files,
  and the same-machine endpoint registry's file.
- **The orientation rule now says that Cloyt and JAStudio have stored data,** and that a change that breaks it is made
  knowingly, with a changelog entry that says what it breaks.

## State of the groups

| Group | Topic | State |
|---|---|---|
| 1, the recurring terms | [Public renames, group 1: the recurring terms](cloyt:topic?id=c4347ace98614e8da4edec174ef66391) | Decided 2026-12-20. Renamed in the commit "Standard terms in the public API, group 1". Row 2's `OnHandoverRequested` was renamed with group 2 |
| 2, the recurring shapes | [Public renames, group 2: the recurring shapes](cloyt:topic?id=18f84ea106824c468cb9b413b062d051) | Decided 2026-12-20. Renamed in the commit "Standard shapes in the public API, group 2" |
| 3, handover between processes | [Public renames, group 3: handover between processes](cloyt:topic?id=52477410c04d4cb9b16b4434179d7123) | Decided 2026-12-20: "go". The parameters `timeout` and `successorAnnouncementTimeout`, and the noun spelled "handover". Renamed in the commit "Handover between processes, group 3" |
| 4, peers, discovery and readiness | [Public renames, group 4: peers, discovery and readiness](cloyt:topic?id=5b7cd4ea60234bc3bef8d840edf033f0) | Decided 2026-12-20: "Go". `EndpointBuilder.ConfigureTransport(registerTransport)`, `EndpointBuilder.SetHandlerAvailabilityTimeout`, `ExactlyOnceEndpointBuilder.UseRetryPolicy`, `EndpointDeclaration.UnqueuedPeers`, `ReadinessTypes.From`, `FromAssemblyContaining` and `FromNamespaceOf(ancestorLevels)`, `TessageHandlerMap`, and "the handler map" for "the roster" |
| 5, retrying an at-least-once tommand | [Public renames, group 5: retrying an at-least-once tommand](cloyt:topic?id=8a1313b3fd2b48b78382eac6224f7c5e) | Decided 2026-12-20: "go". `ITommandHandlingAttempt.CommitRecord` and `CommitRecordAsync`, `FailingDuration`, `TommandExecutionPolicy.HandlingAttemptTimeout`, `IRetryPolicy<TTommand>.Decide`, the parameter `maxRetryDuration` |
| 6, failed tessages and administration | [Public renames, group 6: failed tessages and administration](cloyt:topic?id=5a2683d484934530b4c5c60d6555d263) | Decided 2026-12-20: "go". `FailingDuration` on the three administration types, `IAdministrationTeventsDropped` with `EarliestDroppedAt`, `ITessagingAdministration.Navigator` |
| 7, the handling order and tevent observation | [Public renames, group 7: the handling order and tevent observation](cloyt:topic?id=af6a7f9e70064ef3be1c8e73efe3ac86) | Decided 2026-12-20: "go". `HandlingOrder.Ordered` and `Unordered`, `PartitionHandlingOrderBy(partitioner)`, `ForTeventsPerUnitOfWork`, `ProtocolVersionMismatchException` with `EndpointProtocolVersion` and `LocalProtocolVersion`, `OrderingPartitionId.FromName`. In prose a tessage is "ordered" or "unordered", and a partitioner "returns null for" a tessage. "Admit" stays, and so do `IOrderingPartitions.TakeOffline` and `BringOnline` |
| 8, endpoint registries | [Public renames, group 8: endpoint registries](cloyt:topic?id=f6b711acd89947849cfa8db1d2a2a737) | Decided 2026-12-20: "Go". `EndpointRegistryServer.Address`, `StartListeningAt(address)`, `NetworkEndpointRegistry.Open(registryName, serverAddress)`, `TcpEndpointTransport(listenAddress)` |
| 9, the testing host | [Public renames, group 9: the testing host](cloyt:topic?id=3c4c05a1319b477081e5f4ac1f3d01f5) | Decided 2026-12-20: "go". `TestingEndpointHost.AwaitFatalStopAsync`, `AwaitHandlingFailureAsync` and `UseDatabasePerEndpointId`, `EndpointHandlingFailure`, `IConnectionFailingEndpoint` with `StartListeningOnNamedPipe` and `StartListeningOnTcp`, the parameter `onClientConnected`, `ConnectionFailure.ImmediateDisconnect` |
| 10, declaring a memory image state store | [Public renames, group 10: declaring a memory image state store](cloyt:topic?id=147c8e62baaf40dfbc8b554765fcf7c4) | Decided 2026-12-20: "go". `MemoryImageStateStoreBuilder.WaitForStorageRelease(timeout)`, the parameters `maxThreads`, `getFolder` and `getKeys`, `TaggregateFilesBuilder.UseFolder`, `UseMemoryPackCache` on both builders, `TaggregateFilesBuilderTestingCE.UseInMemoryFileSystem(fileSystem)`. A declaration named by a bare noun stays: `MemoryImageStateStoreBuilder.Taggregate` and `Index`. Renamed in the commit "Declaring a memory image state store, group 10" |
| 11, a memory image state store's files and tables | [Public renames, group 11: a memory image state store's files and tables](cloyt:topic?id=62be1c3000264a3f98381ddb5030ceda) | Decided 2026-12-20: "go". `ITaggregateJsonFiles.GetFileText` and `DeserializeTaggregate`, `TaggregateFileIdentity`, `ITaggregateTables.RunWithTablesLockedAsync(purpose, timeout, batch, cancellationToken)`, `StorageChanges`, the parameter `beforeLoad` of `IMemoryImageStateStore.LoadFromStorage`, `Testing.IInMemoryFileSystem`. Its members named as .NET's `File` has them stay. Renamed in the commit "A memory image state store's files and tables, group 11" |
| 12, taggregates and taggregate stores | [Public renames, group 12: taggregates and taggregate stores](cloyt:topic?id=83b6cb2415da4e98ae648374e14439b7) | Decided 2026-12-20: "go". `ITaggregateStoreReader.GetReference`, `ITaggregateReferenceCE.CurrentOrNone` and `SelectExisting`, `SnapshotRoundTrip.FindDifferences`, `BoundSharedTomponentSlot` with `SharedTomponentSlot.BindTo(owner)` and the parameter `getTomponent`, `ITeventEntityIdGetterSetter` and `ITeventEntityIdGetter` with `GetEntityId`, and the spelling `ReadOnly` in `ITeventStoreReader.GetReadOnlyCopyOfVersion` and the tuery `GetReadOnlyCopyOfTaggregateVersion`. Stay: `IEntityCollectionManager.AddByPublishing` and `AddWhileRestoring`, the `…Internal` members, `IReadOnlyEntityCollection.InCreationOrder`, and declarations that are the noun of what they declare. Renamed in the commit "Taggregates and taggregate stores, group 12", for the release after 0.90.0-alpha |
| 13, tessage type markers and the tevent wrapper | [Public renames, group 13: tessage type markers and the tevent wrapper](cloyt:topic?id=0af2d2b26df94e4ca2b6fc6ec5aeb822) | Decided 2026-12-20: "Otherwise it looks good", and of the spelling: "If .NET itself is unable to spell readonly, we do what .NET does". `TessageTypes.IResultCreatingTuery` and `IRemotableResultCreatingTuery`, `PublisherTevent.GetWrapperInterfaceType`, `PublisherTeventCE.SelectTevents`, the tuery `DocumentDbApi.TueryApi.GetReadOnlyCopyOfDocument`. Stay: the `IMustBeSentTransactionally` family, `IExactlyOneReceiverTessage`, `NewableResultLink`. Renamed in the commit "Tessage type markers and the tevent wrapper, group 13" |
| 14, small utilities and tevent dispatch | [Public renames, group 14: small utilities and tevent dispatch](cloyt:topic?id=e16d13c2a02d4b30ba95e182f09eb0a2) | Decided 2026-12-20: "Go :)". `IDeduplicatingFailureReporter` and `IDeduplicatingFailureReporter<TKey>` with `ReportSuccess`, `Reset(key)` and `New(onFailure, onRecovery)`, `ProcessIdentity.Current`, `TestEnv.PerformanceTimingAssertionsEnabled`, `ISerializationSamples.FromFolder(folder, storedClassAssemblies, declareTypes)`, `IMutableTeventDispatcher.CanHandle`, `SelfGeneratingQueryModel.CanApplyTevent`, `IAsyncLock.SetStackTraceFetchTimeout(timeout)`, `ReadOnlyCollectionsBX`, `TeventStoreRegistrar.TeventStoreWithMigrations(getMigrations, declare)`, the parameters `maxAttempts`, `action`, `singular` and `tevent`. `EnumerableBX.ChopIntoSizesOf` is deleted for .NET's `Chunk`. A factory on an interface stays `New`: the keyed reporter's factory moved to `IDeduplicatingFailureReporter.New<TKey>`, and the interface that held only it is gone. Renamed in the commit "Small utilities and tevent dispatch, group 14" |

Groups 4 to 9 are renamed in the commit "Standard terms and shapes in the public API, groups 4 to 9". Groups 4 to 11
are released as Compze 0.90.0-alpha, on main since 2026-12-20 17:08 UTC. Groups 1 to 3 went out as 0.88.0-alpha.
Groups 12 and 13 are released as Compze 0.92.0-alpha, on main since 2026-12-20 19:52 UTC, with Compze.DependencyInjection
0.72.0-alpha. Group 14 is released as Compze 0.93.0-alpha, on main since 2026-12-20 21:56 UTC. With it every group of
Compze's own public renames is released. What is left for Magnus are the sibling fprojs' groups, below.

| Group 1's prose | the same topic | Reworded in the published pages, the READMEs, the public types' doc comments and the exception, log and analyzer messages. Not yet: internals, the inbox coordinator's assertions, specifications' own texts, `dev_docs`, the rules |

Two snames of group 1 were derived from his choices and shown to him afterwards:
`TestingEndpointHost.DisposeWithoutAwaitingTessagesInFlightAsync` and `Exceptions.EndpointNotReadyException`.

## Sibling fprojs

Decided 2026-12-20, by Magnus's "go" on
[Compze.TypeIdentifiers: ITypeMap should list the assemblies it maps](cloyt:topic?id=0950ea04a2314ff2aa871ac7235bb7b3),
for the rows put to him on [More of them](cloyt:topic?id=b00957b4fedb4cc38c0f70113199bb2c). ti-head's haigent makes them,
in one release of Compze.TypeIdentifiers, 0.72.0-alpha. They are not part of this pow's work. Magnus approved the five
snames on [More of them](cloyt:topic?id=b00957b4fedb4cc38c0f70113199bb2c) too: "Those names are all approved. Go :)".

**Released, 2026-12-20:** Compze.TypeIdentifiers 0.72.0-alpha has all five. Compze takes it since 0.87.0-alpha, where
`BuildDataVersions.cs` of Compze.Serialization.Testing reads `ITypeMap.Assemblies`. Compze.Infrastructure's main has
none of the old snames left in its source.

| Today | After |
|---|---|
| `ITypeMap.TypesMappedToAGuidOfTheirOwn` | `ITypeMap.MappedTypes` |
| `ITypeMap.OpenGenericTypesMappedToAGuidOfTheirOwn` | `ITypeMap.MappedOpenGenericTypes` |
| `ITypeMap.TypesOfTheAssembliesDeclaredStableNamed` | `ITypeMap.StableNamedAssemblyTypes` |
| `ITypeMap.KeepsTheNameOf(type)` | `ITypeMap.IsStableNamed(type)` |
| `ITypeMapCE.AssembliesOfItsTypes()`, in Compze.Internals.Serialization | `ITypeMap.Assemblies`, a member of the map. The extension is deleted |

### The sibling groups

The other sibling candidates go to Magnus as groups, one topic at a time, as Compze's own did. Each fproj's head reads
its table before it is posted and corrects it. On Magnus's go the head makes the change and releases it, and Compze
follows with a package upgrade that moves its callers. Nothing in another fproj is changed from this pow.

| Sibling group | Topic | State |
|---|---|---|
| 1, Compze.Infrastructure's database process locks | [Public renames, sibling group 1: Compze.Infrastructure's database process locks](cloyt:topic?id=1ea4e077d89c426cb077e80679ed3b7b) | Decided 2026-12-20: "go", the table below. infra-head releases it first and alone, as the Sql packages' 0.81.0-alpha. ti-head then releases Compze.TypeIdentifiers on it, whose interner persistence calls `CreateDedicatedPool`, `CreateSessionScopedLock` and `RunWithLockHeld`: an older Compze.TypeIdentifiers with the new Sql packages fails at run time. Compze raises both together. **Released:** the Sql packages 0.81.0-alpha, the interner backends 0.72.0-alpha on them, and Compze 0.94.0-alpha on both, on main since 2026-12-20 22:33 UTC |
| 2, Compze.Infrastructure's stored JSON and serialized data migrations | [Public renames, sibling group 2: Compze.Infrastructure's stored JSON and serialized data migrations](cloyt:topic?id=f4c1a70253234ceaadba7ac86b8267cc) | Decided 2026-12-20: "go", the table below. infra-head makes it together with sibling group 3, as one breaking release of its packages after the lock renames. Compze follows, and Cloyt, which uses both values of `TestDatabaseSchemas` in five files. **Released:** Compze.Internals.Serialization 0.80.0-alpha, Compze.SerializedData 0.2.0-alpha and the Sql packages 0.82.0-alpha, and Compze 0.96.0-alpha on them |
| 3, Compze.Infrastructure's unit of work participation | [Public renames, sibling group 3: Compze.Infrastructure's unit of work participation](cloyt:topic?id=c9837c863ba046aeb8311c5147451aca) | Decided 2026-12-20: "go", the table below. infra-head makes it in one change with sibling group 2. Compze follows: Compze.Tessaging calls three of the four in 12 places, Compze.Teventive the fourth in 2. **Released:** Compze.UnitOfWork and Compze.Internals.UnitOfWork 0.80.0-alpha, and Compze 0.96.0-alpha on them |
| 4, Compze.TypeIdentifiers' mapper attribute and interner | [Public renames, sibling group 4: Compze.TypeIdentifiers' mapper attribute and interner](cloyt:topic?id=ca991c8ecc5b4208b4576f44b3f1179d) | Decided 2026-12-20: "go", the table below. ti-head makes it and releases the four together as one breaking release, with a trial pack first. Compze follows in Compze.DocumentDb, two specification classes and the AccountManagement sample. **Released:** Compze.TypeIdentifiers 0.73.0-alpha, its interner 0.74.0-alpha and the backends 0.73.0-alpha, and Compze 0.95.0-alpha on them, on main since 2026-12-20 22:46 UTC |
| 5, Compze.Threading's locks, awaitables and exceptions | [Public renames, sibling group 5: Compze.Threading's locks, awaitables and exceptions](cloyt:topic?id=44457789af13411f9c47533fcaf47817) | Decided 2026-12-20: "go", the table below. threading-head makes it and releases Compze.Threading, Compze.Threading.Interprocess and Compze.Threading.Testing. Compze follows in the 13 files that use these snames. **Released:** Compze.Threading 0.32.0, Interprocess 0.33.0-alpha and Threading.Testing 0.30.0-alpha, with `ILockInternals` made internal, and Compze 0.97.0-alpha on their patches 0.32.1 and 0.33.2-alpha |
| 6, Compze.DependencyInjection's registration chain | [Public renames, sibling group 6: Compze.DependencyInjection's registration chain](cloyt:topic?id=63ace58ee3fd4257bbb3d0fb541c4a1b) | Decided 2026-12-20: "Leave these", and to the question whether that meant only this group: "This group". All eight rows stay as they are, among them `IScopeResolverCE.RequireSynchronousDisposeMethodOfAllResolvedComponents`, the `…RegistrationWithoutInstantiationSpec` types and `InvalidLifeStyleCombinationException`. He gave no reason. di-head makes nothing from the group |
| 7, Compze.DbPool and Compze.Utilities | [Public renames, sibling group 7: Compze.DbPool and Compze.Utilities](cloyt:topic?id=3728348a10c84d1089816ed04f446a4c) | Decided 2026-12-20: "go", the table below. dbpool-head releases its three rows as Compze.DbPool 0.42.0-alpha. utilities-head released the shared scenario rows as Compze.xUnit 0.18.0-beta and releases the assertion row as Compze.Must 0.21.0. The seven holder classes of Compze.Contracts are decided and wait for the next break of Compze.Contracts. **Released:** Compze.DbPool 0.42.0-alpha, Compze.xUnit 0.18.0-beta and Compze.Must 0.21.0. Compze takes Compze.xUnit since 0.96.0-alpha and the other two since 0.97.0-alpha |
| The last group, Compze's development commands | [Renames, last group: Compze's development commands and their parameters](cloyt:topic?id=e174b5425f16481d99dcc2066dae4665) | Decided 2026-12-20, by row: rows 1 to 3 "leave", rows 4 to 8 "rename". **Stay:** `C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders`, `C-Wait-ForReleaseToFinishPublishing` and `C-Run-TestRun`. **Renamed:** `C-VM-ConverseWhileTheLabMachineVanishes` is `C-VM-TestLabEndpointInterruptions`, with `-Interruption`, `-SecondsBeforeInterruption`, `-InterruptionSeconds`, `-SecondsAfterRecovery`, `-UsePermanentGuestNeighborEntry` and `-ShowFullExceptions`; `-KeepResultsIn` on `C-Test` and `C-Run-TestRun` is `-ResultsDirectory`; `-RegistryServerListensAt` on `C-VM-StartLabEndpoint` is `-RegistryServerAddress`. Also stay, as the topic said: `C-Split-Project`'s two reference switches and `-OnThisMachine`. The two CI scripts `Wait-ForTheCiRunItReliesOn.ps1` and `Write-ToADriveUntilStopped.ps1` stay too: the first has the shape of the commands he leaves. Renamed in the commit "Development commands, the last group", on main with Compze 0.96.0-alpha. After it one question is left: the mark for extension classes of Compze's own types |

Sibling group 1, as decided:

| Today | After |
|---|---|
| `IDatabaseProcessLocks.TryTakeAskingItsHolderAsync(…)` | `TryTakeWithHandoverAsync(…)` |
| `ProcessLocks.AskingTake`, with `Hold` and `TimeItAsked` | `ProcessLocks.HandoverTakeOutcome`, with `Hold` and `RequestDuration` |
| `IDatabaseProcessLocks.WhoAsksForAsync(lockName)` | `FindHandoverRequesterAsync(lockName)` |
| `IDatabaseProcessLocks.HolderOf(lockName)` and `HolderOfAsync` | `FindRecordedHolder(lockName)` and `FindRecordedHolderAsync`: they read the record of who last took the lock, and don't check that it is still held |
| `IDatabaseProcessLocks.TheirDatabase()` and `TheirDatabaseAsync()` | `GetDatabaseDescription()` and `GetDatabaseDescriptionAsync()` |
| `IDatabaseProcessLocks.TryRunHoldingAsync(…, whileHeld, …)` | `TryRunWithLockHeldAsync(…, work, …)` |
| The parameter `onLostWhileHeld` of `TryTake`, `TryTakeAsync` and `TryTakeWithHandoverAsync` | `onLockLost` |
| `SessionScopedLock<T>.Holding(work)`, two overloads | `RunWithLockHeld(work)` |
| `IPoolableConnection.ThrowAwayItsSession()` | `DiscardSession()` |
| `APoolOfItsOwn(applicationName, maxPoolSize)` and `ASessionScopedLock(applicationName, takeTheLock, releaseTheLock)`, on the three connection pool interfaces | `CreateDedicatedPool(…)` and `CreateSessionScopedLock(applicationName, takeLock, releaseLock)` |
| `PooledDomainDatabase.NumberOfAnEndpointJoining(endpointId)` | `GetOrAssignEndpointNumber(endpointId)`: the first call for an endpoint assigns its number |

- **"Handover" is one word from the lock up:** the lock's holder hands it over to the process that requests it, and
  `ExactlyOnceEndpointBuilder.OnHandoverRequested` is built on exactly this.
- **Stay:** `TryTake`, `TryTakeAsync`, `IDatabaseProcessLockHold` and `SessionScopedLock<T>`.
- **Two stored texts stay as they are:** the request lock's name, "Asking for {lockName}", and the purpose suffix
  ", once its holder lets go of it". Both are written into the lock key and the holder table, so a build with new texts
  and a build with old ones would not see each other's requests.
- **"Refused" becomes "rejected"** in the documentation of `IDatabaseProcessLocks`, in the same change.

Sibling group 2, as decided:

| Today | After |
|---|---|
| `IStoredJson.WhatTheRewriteLost(type, stored, rewritten)` | `DescribeLosses(type, stored, rewritten)`: a line of text for each member whose value the rewrite lost, an empty list when none |
| `IStoredJson.MembersIn(type, json)` | `GetStoredMembers(type, json)` |
| `IStoredJson.Of(typeMap, …)` | `IStoredJson.For(typeMap, …)`, as `ICompzeSerializer.For(typeMap)` |
| The parameter `isAnAbsenceOfAValue` of the three factories of `IStoredJson` | `isNoneType` |
| `StoredMember.HoldsAValue` | `HasValue` |
| `StoredMember.OfItsType` | `FullName` |
| `TestDatabaseSchemas.SetUpByThePool` and `CreatedByTheirUsers` | `CreatedByPool` and `CreatedByUsers` |
| `SerializedDataVersions.VersionOf(assembly)` | `GetVersion(assembly)` |
| `ISerializedDataMigration.From` and `To`, `SerializedDataMigrationResult.From` and `To`, and the parameter `keyOf` of `ISerializedDataMigration.RewriteInBatchesAsync` | `SourceVersions` and `TargetVersions` on both types, and `keySelector` |

- **Stay, because they mirror the serializer's factories:** `IStoredJson.At` and `IStoredJson.SkippingUnknownMembersAt`,
  as `ICompzeSerializer.At` and `ICompzeSerializer.SkippingUnknownMembersAt`.
- **Also stay:** `IStoredJson` itself, `SerializedDataVersions.From(…)`, `ISerializedDataMigration.ExecuteBatchAsync`,
  `RewriteInBatchesAsync` and `VerifyRewrittenValue` with its parameter `asRead`,
  `ISerializedDataStoreMigrator.TakeExclusiveUseAsync`, `VerifyStoredTypesAreMappedAsync` and `MigrateAsync`, and
  `SerializedDataVersionOverrideRegistrar.OverrideSerializedDataVersionOfAssemblyContaining<T>`.
- **Nothing stored or sent depends on these snames.** `TestDatabaseSchemas` is an option of a test's registration.

Sibling group 3, as decided:

| Today | After |
|---|---|
| `IUnitOfWorkResolver.InTheAmbientTransaction(scopeResolver)` | `IUnitOfWorkResolver.JoinAmbientTransaction(scopeResolver)` |
| `IUnitOfWorkResolver.ThatBegan(transaction)` | `IUnitOfWorkResolver.FindManaging(transaction)`: null for a transaction that no runner began |
| `UnitOfWorkId.OfTheAmbientTransaction()` | `UnitOfWorkId.Current`, a property, as .NET's `Transaction.Current` |
| `UnitOfWorkId.TryReportAfterCommit(failure)` | `TryReportPostCommitFailure(failure)` |

- **"Join" and "manage" are the two words of the rule for transactions:** what manages a transaction begins it, and what
  takes part in one joins it.
- **Stays:** `UnitOfWorkParticipation`, the class that holds the four.

Sibling group 4, as decided:

| Today | After |
|---|---|
| `AssemblyTypeMapperAttribute.MapsEveryTypeThatCanBeAValue` | `IsExhaustive`. The analyzer matches the named argument by its spelling, so it and the code fix move with the attribute |
| `ITypeIdInterner.InternedIdsOf(typeId)` | `GetInternedIds(typeId)` |
| `ITypeIdInterner.LoadedInternedIdsOf(typeId)` | `GetLoadedInternedIds(typeId)` |
| `IInternerWriteSession.CurrentNameOf(typeId)` | `FindCurrentName(typeId)` |

- **`IsExhaustive` was picked over `MapsAllDataTypes`:** "exhaustive" is C#'s own word for covering every case, and the
  analyzer's warning names each missing type. The doc comment says which types count.
- **Stay:** `IAssemblyTypeMappingRegistrar.ReadRetiredTypeAs<T>(retiredTypeId)`,
  `ITypeIdInternerPersistence.MutateUnderWriteLock`, `TypeIdInterner.For(persistence, typeMap)`,
  `TypeMappingRegistrar.RequireMappedTypesFromAssemblyContaining<T>()` and
  `TypeMapBuilder.UseStableNameStrategyForAssemblyContaining<T>()`.

Sibling group 5, as decided:

| Today | After |
|---|---|
| `IProcessLock.LastHoldersDescription()` | `FindLastHolderDescription()` |
| `IProcessLockFamily.LockNamed(lockName)` | `CreateLock(lockName)`: in a lock library "get the lock" reads as acquiring it |
| `ILockInternals.SetTimeToWaitForStackTrace(timeToWaitForStackTrace)` | `SetStackTraceFetchTimeout(timeout)`, unless threading-head makes `ILockInternals` internal |
| `TaskAwaitableResumingOnTheThreadPool` and `ValueTaskAwaitableResumingOnTheThreadPool`, each with its `<TResult>` form, `AsyncDisposableResumingOnTheThreadPool`, `AsyncEnumerableResumingOnTheThreadPool<T>` and `AsyncEnumeratorResumingOnTheThreadPool<T>` | `ThreadPoolResumingTaskAwaitable`, `ThreadPoolResumingValueTaskAwaitable`, `ThreadPoolResumingAsyncDisposable`, `ThreadPoolResumingAsyncEnumerable<T>` and `ThreadPoolResumingAsyncEnumerator<T>`: modifier first, as .NET's `ConfiguredTaskAwaitable` |
| `IMutex.Global` and `Local`, `IAwaitableMutex.Global`, `IProcessShared.Global` and `Local`, `IAwaitableProcessShared.Global` | `NewGlobal` and `NewLocal` |
| `TakeLockTimeoutException` | `LockTimeoutException` |
| `AwaitingConditionTimeoutException` | `ConditionWaitTimeoutException` |
| `TestingTaskRunner.WithTimeout(timeout)` | `Create(timeout)`, a factory on a class |
| `IAwaitableMonitor.WithDefaultTimeout()` | Removed: the same as `IAwaitableMonitor.New()` |

- **Stay:** the `…When` family, such as `ReadWhen`, `UpdateWhen` and `TakeReadLockWhen`, where "when" is a condition as
  "while" in LINQ's `TakeWhile`; `RunOnce` with `RunIfFirstCall` and `IsFirstCall`; the members of `IThreadGate`;
  `IGatedCodeSection.LetOneThreadEnterAndReachExit`; `ICriticalSection.Locked(…)` and `IShared<T>.Locked(…)`;
  `LazyBX.ValueIfCreated`, `IProcessLockHold` and `caf()`.

Sibling group 7, as decided:

| Today | After |
|---|---|
| `IDbPool.DatabaseFor(reservationName)` and `DatabaseFor(sharedReservation)` | `GetDatabase(…)`, both overloads: the call gives a handle and reserves nothing itself, as `IMongoClient.GetDatabase` |
| `IReservedDatabase.SharedWithAnotherProcess()` and `SharedWithAnotherProcessAsync()` | `ShareReservation()` and `ShareReservationAsync()` |
| `IDbPool.MsSql()`, `IDbPool.PgSql()` and `IDbPool.MySql()` | `IDbPool.NewMsSql()`, `NewPgSql()` and `NewMySql()` |
| `xUnitBDD.ScenarioOfTheClass` | `SharedScenario` |
| `ISharesOneScenario.Once(action)` and `Once(built)` | `RunOnce(action)` and `BuildOnce(build)`. Cloyt calls it about 1,400 times in 601 files, which utilities-head reported on the topic after the decision |
| `AssertionPrimitive.RunAssertionThatANullValueFails(…)` | `RunAssertionRequiringValue(…)` |
| Compze.Contracts' holder classes `TNotNull`, `TStructNotDefault`, `IDisposableNotDisposed`, `StringNotNullOrEmpty`, `StringNotNullEmptyOrWhitespace`, `TAssertions` and `BoolAssert` | `NotNullAssertions`, `NotDefaultAssertions`, `NotDisposedAssertions`, `StringNotNullOrEmptyAssertions`, `StringNotNullEmptyOrWhitespaceAssertions`, `PipeAssertions` and `ConditionAssertions`, with the next break of Compze.Contracts: renaming a holder class breaks binary compatibility through six fprojs |

- **Stay in Compze.DbPool:** `IDbPool.DeclareSchema`, `OpenConnection` and `OpenConnectionAsync`, `WithConnectionSettings`,
  `SharedReservation.Parse`, and `CommitDurability.Fastest`, `Full` and `Delayed`, which are SQL Server's own terms.

## The mark of extension classes of Compze's own types

Decided 2026-12-20 on [The mark for extension classes of Compze's own types: `Extensions` or `MI`?](cloyt:topic?id=5973a84fa731466da347e3e9308f16ee):
"Where MI fits use MI. If it is not some random extension, but part of the main API of the type, I think MI is good".

- **`{TypeName}MI`, for mixin:** extension members that are part of the main API of a type of ours, declared beside the
  type in its own package. 15 classes: `PublisherTeventMI`, the nine `…RegistrarMI` classes, `ITaggregateReferenceMI`,
  `TeventSubscriberMI`, the internal `PeerLifecycleObserverMI`, and two that ended in `Extensions`, `TeventStoreMI` and
  `NavigationSpecificationTessageMI`.
- **`{TypeName}{Feature}Extensions`:** extensions that another package adds to a type of ours. 6 classes that ended in
  `CE`: `EndpointBuilderTestingExtensions`, `EndpointTestingExtensions`, `TaggregateFilesBuilderMemoryPackExtensions`,
  `TaggregateRowsBuilderMemoryPackExtensions`, `TaggregateFilesBuilderTestingExtensions`, and the specifications'
  `NetworkEndpointRegistryTestingExtensions`. He named no suffix for these: `Extensions` was the other option of the
  question, and he had said that `CE` is a mistake on anything but a bux.
- **Stay:** `EndpointBuilderDocumentDbExtensions`, `PollAwaitExtensions`, `TypeTExtensions` and
  `TeventStoreTestingExtensions`, which are no mixins.
- Renamed in the commit "Extension classes: MI for a mixin, Extensions for the rest", released as Compze 0.96.0-alpha. The rule
  `.claude/rules/path-scoped/csharp-code.md` says it. Compze.DependencyInjection's four `CE` classes are di-head's.

## Package moves in Compze for the sibling groups

Each head's release is taken by Compze in a move of its own, released through compze-head's freeze. A move raises
together every package that fails at run time against an earlier version of another.

| Move | What Compze takes | State |
|---|---|---|
| 1 | The Sql packages 0.81.0-alpha and the interner backends 0.72.0-alpha: sibling group 1 | Released as Compze 0.94.0-alpha |
| 2 | Compze.TypeIdentifiers 0.73.0-alpha, its interner 0.74.0-alpha, the backends 0.73.0-alpha: sibling group 4 | Released as Compze 0.95.0-alpha |
| 3 | infra-head's Serialization 0.80.0-alpha, SerializedData 0.2.0-alpha, Sql 0.82.0-alpha and UnitOfWork 0.80.0-alpha: sibling groups 2 and 3 | Released as Compze 0.96.0-alpha, on main since 2026-12-20 23:20 UTC, with the development commands and the marks of the classes of extensions |
| 4 | Compze.Threading 0.32.1, Interprocess 0.33.2-alpha, Threading.Testing 0.30.0-alpha, Compze.Must 0.21.0, Compze.DependencyInjection 0.73.0-alpha, whose four `CE` classes became `MI`, Compze.DbPool 0.42.0-alpha with its service tool, and infra-head's Sql 0.83.0-alpha, Logging 0.76.0-alpha, TransactionsBX 0.79.0-alpha, UnitOfWork 0.81.0-alpha and SerializedData 0.3.0-alpha: sibling groups 5 and 7 | Released as Compze 0.97.0-alpha, on main since 2026-12-21 01:09 UTC. Compze.Threading 0.32.0 was a binary break, so every fproj released on it in turn and Compze took the whole set in one move |

Compze.xUnit 0.18.0-beta, with the shared scenario renames, needs only its version raised: Compze uses neither sname.

The list of candidates was read from the packages of the morning of 2026-12-20. Each group's table is read again from
its fproj's main before it is posted.

## How the public surface was listed

A script read every public type and member from the 28 assemblies that main builds under `src`, and their doc comments
from the XML documentation files: 391 types, 664 members and 757 parameters, with 958 lines of doc comments. About 100
of the types and members are candidates for a rename, by one reading of the list. The same script on the sibling
fprojs' newest packages in the NuGet cache gave 288 types and 734 members, with about 45 candidates.
