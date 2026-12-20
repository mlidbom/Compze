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
  and its three topics. Nothing of them is decided yet.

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

## How the public surface was listed

A script read every public type and member from the 28 assemblies that main builds under `src`, and their doc comments
from the XML documentation files: 391 types, 664 members and 757 parameters, with 958 lines of doc comments. About 100
of the types and members are candidates for a rename, by one reading of the list. The same script on the sibling
fprojs' newest packages in the NuGet cache gave 288 types and 734 members, with about 45 candidates.
