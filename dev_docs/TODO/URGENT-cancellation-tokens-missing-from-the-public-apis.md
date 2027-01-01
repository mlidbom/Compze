# URGENT: cancellation tokens missing from Compze's public APIs

**Urgent.** Put in the backlog by Magnus on 2026-11-27, when the names of item 48's asynchronous navigators and updates
were reviewed: "Add a big fat urgent todo somewhere that we should look through our APIs for missing cancellation tokens
parameters...".

## Done, December 2026

Tessaging and the taggregate stores take the caller's token, and pass it down to where they wait: sending and publishing
exactly-once, the inbox's handling, failed-tessage recovery and retries, recording a peer's advertisement, the
exactly-once delivery streams, a receiver's handlers, an endpoint's and a host's start and stop, readiness, an explicit
client's discovery, the observation queues' drain, the local typermedia navigators, endpoint administration, the
taggregate update locks, and the SQL process lock's keepalive. So do `IAsyncLock` and `RunOnce`, and the testing aids
`IThreadGate`, `TimeAsserter`, `PollAwait` and `TestingEndpointHost.AwaitEndpointsHaveDiscoveredEachOtherAsync`.

## Still open

| Seam | What to do | How to specify it |
| --- | --- | --- |
| The memory image state store's storage maintenance: `IMemoryImageStateStore.LoadFromStorage` and `WriteAllToStorage` | Bound the first load's wait for the storage's lock, and the bulk work on the files or the database. | Cancel while another holds the storage's lock, and between complete write units. Reopen the store and verify journal recovery. |
| The tevent store's streaming and migrations: `ITeventStore.StreamTevents`, `StreamTaggregateIdsInCreationOrder` and `PersistMigrations` | Give callers a cancellable boundary at a batch or a taggregate. | Cancel during a stream of several batches, or between migration transactions. Verify what was committed and where a later run resumes. |
| The reads of one taggregate from the tevent store: `ITeventStoreReader.GetHistory` and `ITeventStoreReader.GetReadOnlyCopyOfVersion`, and `ITaggregateStoreReader.Get` and `ITaggregateStoreReader.TryGet` | Carry the caller's token to the command that reads the history, and to the reader's iteration. Since Compze.Tessaging 0.123.0-alpha, an endpoint that hands over to its successor cancels its slow tueries. A handler that is reading a long history can't pass the token on, so the stop waits for the read. In the memory image state store, `ITaggregateStoreReader.Get` and `ITaggregateStoreReader.TryGet` wait only when they load the store: at its first use, and after a commit in doubt. That load is the one in the first row. | Cancel during the read of a long history, on each database. |
| The document db: `IDocumentDbReader`, `IDocumentDbBulkReader` and `IDocumentDbUpdater` | Carry the caller's token to the document row locks, the commands and the reader's iteration. | Cancel a blocked update or bulk read on each provider. A rolled-back unit of work leaves the stored documents intact. |
| Type-id interning: `ITypeIdInterner` | Pass cancellation through the cold load and the serialized writes. It is in the Compze.TypeIdentifiers fproj, so it is a wish for that fproj's head. | Cancel behind a writer. Concurrent interning afterwards yields one durable id for the spelling. |

## Where the token goes

Magnus decided this on topic 70, 2026-12-02: a parameter that callers pass much more rarely than the cancellation token,
and that is optional, goes after the token, so that most callers need not name it. A required parameter stays first, as
does an optional one that callers pass more often than the token. Such a declaration suppresses CA1068, the analyzer that
wants the token last, citing the decision, as `IEndpoint.AwaitReadinessAsync` does.
