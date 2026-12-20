# Standard terminology in Compze: the term sheet

The record, for the aigents that make the changes, of what Magnus has decided in the pow
[odd-non-standard-terminology-inventory](pow:47a21e47bc624c6fbba522197e9b88a8). It began on the topic
[Finding and correcting strange/odd/non-standard/confusing naming in compze code.](cloyt:topic?id=c30c65eedc7d44f2a61da9a58d8b4b22):
Compze's snames, doc comments, published pages and rules say everyday words where a standard technical term exists, such
as "keep" for store, and many snames are phrases. Client fprojs copy them.

Only what is decided is here. A row is added when Magnus has answered its group, with the date and the topic.

## How the work runs

- **Magnus reviews every public rename himself, in groups of about 10,** one topic for each group, listed on
  [Public renames in Compze: how many, and the groups you would review](cloyt:topic?id=5fe16a46440c420d89d43df5fd185919).
  Groups 1 and 2 are the recurring terms and shapes, which settle many rows of the later groups.
- **No code changes until he has answered the groups.**
- **The public surface goes first,** in one release, with a list of old and new snames that the client fprojs' aigents
  replay: snames, their doc comments, the pages published on compze.net and exception messages.
- **Internals and comments follow,** an area at a time. Their snames are not put to Magnus.
- **No ban list.** The texts aigents copy from are reworded. A shared skill of before-and-after pairs is written after
  the review: [A shared skill for standard naming: before and after, and what to avoid](cloyt:topic?id=a58a7ef619434b4e9eee1f428ad8bc92).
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

Put to Magnus on [Public renames, group 2: the recurring shapes](cloyt:topic?id=18f84ea106824c468cb9b413b062d051).
Not decided yet.

## Stored spellings

- **Decided and done, 2026-12-20:** the 58 constants that spell SQL columns are string literals, each with the comment
  `//Not nameof so that code refactoring does not break storage`, and so is the folder of the same-machine endpoint
  registry's files:
  [Stored spellings 1: column spellings become literals, so that a C# rename cannot rename a column](cloyt:topic?id=bada80d7fdfa4bc0be71b33ddd51c227).
  Renaming such a constant no longer changes what is stored. Its literal is never changed with it.
- **Put to Magnus, not decided:** a specification of Compze's tables and columns and of the JSON it writes for itself,
  [Stored spellings 2: a specification that fails when a build changes what Compze stores for itself](cloyt:topic?id=da895802deb3419b8cd32d689bc72da8).
- **Put to Magnus, not decided:** what a JSON key does when its property is renamed,
  [Stored spellings 3: what happens to a JSON key when its property is renamed](cloyt:topic?id=469203e6c1a64c4c96015952be256468).
  Until he answers, a serialized property is not renamed: `AttemptState.FailedTries`, stored in the `TommandAttempts`
  table, keeps its sname.
- **Compze's own JSON is outside the planned data migration tooling,** by the answer of the aigent that designs it: the
  state of a tommand attempt, the tommand runner's ownership, the commit journal of a memory image state store in files,
  and the same-machine endpoint registry's file.
- **The orientation rule now says that Cloyt and JAStudio have stored data,** and that a change that breaks it is made
  knowingly, with a changelog entry that says what it breaks.

## State of the groups

| Group | Topic | State |
|---|---|---|
| 1, the recurring terms | [Public renames, group 1: the recurring terms](cloyt:topic?id=c4347ace98614e8da4edec174ef66391) | Decided 2026-12-20. Renamed in the commit "Standard terms in the public API, group 1". Row 2's `OnHandoverRequested` waits for group 2 |
| 2, the recurring shapes | [Public renames, group 2: the recurring shapes](cloyt:topic?id=18f84ea106824c468cb9b413b062d051) | Put to Magnus |
| 3 to 14 | listed on [Public renames in Compze: how many, and the groups you would review](cloyt:topic?id=5fe16a46440c420d89d43df5fd185919) | Not yet put to him: handover between processes; peers, discovery and readiness; retrying an at-least-once tommand; failed tessages and administration; handling order and tevent observation; endpoint registries; the testing host; declaring a memory image state store; its files and tables; taggregates and taggregate stores; tessage type markers; small utilities |

Two snames of group 1 were derived from his choices and shown to him afterwards:
`TestingEndpointHost.DisposeWithoutAwaitingTessagesInFlightAsync` and `Exceptions.EndpointNotReadyException`.

## How the public surface was listed

A script read every public type and member from the 28 assemblies that main builds under `src`, and their doc comments
from the XML documentation files: 391 types, 664 members and 757 parameters, with 958 lines of doc comments. About 100
of the types and members are candidates for a rename, by one reading of the list. The same script on the sibling
fprojs' newest packages in the NuGet cache gave 288 types and 734 members, with about 45 candidates.
