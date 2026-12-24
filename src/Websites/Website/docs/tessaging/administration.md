# Administering endpoints

An exactly-once endpoint retries a tessage whose handling fails, for as long as its `RetryPolicy` allows. Then it
marks the tessage failed, and goes on with the tessages behind it. A tessage it can't deserialize it marks failed at its
first handling attempt. Administration is how you see such tessages, retry
them once their cause is fixed, and are notified of failures as they happen.

Every endpoint serves its own administration. For now it is reached in the endpoint's own process: every endpoint's
container has an `ITessagingAdministration`, whose `Navigator` navigates the endpoint's administration API.

## Listing and retrying failed tessages

The administration API is a typermedia API of its own. `EndpointAdministration` holds where it starts, and each
resource holds the tueries and tommands that go on from it, such as the next page and the retry:

[!code-csharp[](administration.cs#retrying_failed_tessages)]

- **Pages hold at most 100 failed tessages, oldest mark first.** Ties follow inbox admission order. Follow each page's
  `Next` tuery until it is null. A retry that fails again moves to its new mark time, so it can appear twice during one
  traversal. A best-effort endpoint has no inbox and returns an empty page.
- **Start at a mark time** with `EndpointAdministration.FailedTessagesMarkedSince(time)`. The time is inclusive.
  The inbox takes a mark's time before its transaction commits. A poller starting from its last observed timestamp can
  skip a mark with an earlier time that commits later. To follow marks as they happen, observe `ITessageMarkedFailed`
  and recover from `IAdministrationTeventsDropped.EarliestDroppedAt`.
- **Read the application tessage** with `EndpointAdministration.FailedTessagesOf<TTessage>(markedSince)`. The time is
  optional. The endpoint selects matching tessages, including derived types, before it takes a page. Each entry's
  `Tessage` is deserialized by the endpoint. For a publisher tevent it is the wrapped tevent. If a matching stored body
  cannot be deserialized, the typed read fails. The untyped read still gives its stored body and retry tommand. Reading a
  typed page from an endpoint that does not own its inbox first refreshes its type catalog to include types marked by the
  running owner.
- **Look up a known ID** with `EndpointAdministration.FailedTessageWithId(id)` or `FailedTessageWithId<TTessage>(id)`.
  Each returns `Option.None` when the inbox has no current failure for that ID. The typed lookup also returns
  `Option.None` when the type differs.
- **A failed tessage shows what failed and how:** its sender, its type's name, its body as the endpoint's serializer
  wrote it, how many of its handling attempts failed, for how long it failed, when it was marked failed, and what its last attempt
  failed with.
- **A retried tessage is handled out of order.** Marking it failed took it out of its sender's order, and a retry
  can't give that place back. The inbox handles it as a tessage just received, and its retry policy starts over.
- **Retrying is safe to repeat.** Posting a retry for a tessage that isn't marked failed any more, such as one retried
  already, does nothing.
- A terminally failed nontransactional at-least-once tommand exposes a null `Retry`. Its guaranteed failure result
  has already committed. Resume the domain operation by sending another tommand with a new identity.
- **A failed tessage is still listed when its type has gone from the endpoint's code since it was marked failed:** deleted,
  or without its [type id](~/docs/type-ids.md). The same goes for a tevent when the type of its publisher wrapper has gone.
  - It is listed under the last name its type had, and `ITessageMarkedFailed` reports it under that name after each start
    of the endpoint, without the tessage itself.
  - It has no retry, since nothing could handle it: its `Retry` is null. Posting a retry taken while the endpoint still had
    the type throws an `InvalidOperationException`, and leaves the tessage marked failed.
  - Typed reads skip it.
  - Once the endpoint has the type again, the tessage is read, reported and retried as any other.
  - A tessage that isn't handled yet, or not sent yet, is another matter: the endpoint doesn't start without its type. See
    [Deleting a tessage type](#deleting-a-tessage-type).
- **Retry while the endpoint runs.** A retry posted before the endpoint has started, or after its stop has ended, is
  rejected.
- **Not within a transaction.** As with every navigator of remote APIs, navigating within a transaction fails.
- **A cancellation token ends the wait.** `GetAsync` and `PostAsync` take one. A retry cancelled before the endpoint
  recorded it leaves the tessage marked failed, to be retried again; one the endpoint has recorded completes.

The administration API's tueries and tommands are only for `IAdministrationNavigator`, and the application's navigator
doesn't take them, nor the other way round: the compiler keeps the two apart.

## Deleting a tessage type

An endpoint doesn't start while it has something left to do with a tessage whose type is gone from its code: deleted, or
without its [type id](~/docs/type-ids.md). That is:

- **a tevent or a tommand that it has yet to send,** to any endpoint, whether that endpoint is running, down, or gone for
  good;
- **a tessage it has received and not handled yet;**
- **a [scheduled tevent](scheduled-tevents.md)** that it has yet to publish.

It has promised to deliver or handle each of them, and it can't without the type. The start fails before the endpoint
sends or handles anything, so the earlier version can go on where it was. If the endpoint
[hands over between processes](endpoints.md#the-lifecycle), the earlier version has stopped by then, and you start it again. The
error names each type, says how many tessages wait, and for which endpoints, and what you can do. For a tevent scheduled
with Compze 0.104.0-alpha or earlier, it can have the type's id in place of the name.

To delete a type without meeting that error:

1. **Release a version that has the type, but no longer publishes, sends or schedules it.** The endpoints that receive it
   still handle it.
2. **Wait until nothing of the type is left.** This lists what is left, for an endpoint named `Orders`, in its domain
   database. PostgreSQL has `false` in place of the zeros after `IsReceived` and `IsStranded`:

   ```sql
   -- To send: by type and receiving endpoint. A tevent's type is listed inside that of its wrapper, such as PublisherTevent`1[[Sales.OrderPlaced, Sales]].
   -- Held: how many of them are held for an endpoint that Orders requires and hasn't discovered since it started.
   SELECT n.CurrentName, d.EndpointId, COUNT(*) AS Tessages, COUNT(h.TessageId) AS Held
   FROM Orders_OutboxTessages t
   INNER JOIN Orders_OutboxTessageDispatching d ON d.TessageId = t.TessageId
   INNER JOIN TypeIds n ON n.Id = t.TypeId
   LEFT JOIN Orders_OutboxHeldTevents h ON h.EndpointId = d.EndpointId AND h.TessageId = d.TessageId
   WHERE d.IsReceived = 0 AND d.IsStranded = 0
   GROUP BY n.CurrentName, d.EndpointId;

   -- To handle: by type. Scheduled tevents are listed as ScheduledTeventPublication, and have their type's id in their Body.
   SELECT n.CurrentName, COUNT(*) AS Tessages
   FROM Orders_InboxTessages t
   INNER JOIN TypeIds n ON n.Id = t.TypeId
   WHERE t.Status = 0
   GROUP BY n.CurrentName;
   ```

3. **Release a version without the type.**

When something is left that nobody needs any more, such as tevents for an endpoint that will never return, delete it with
the SQL that the error gives. First stop every process that runs the endpoint, whatever its version: one that runs has the
tessages in memory, and may still send or handle them. What the endpoint sends afterwards still arrives once and in order.

These don't prevent the start:

- **A tessage marked failed.** It is listed without its type, as described [above](#listing-and-retrying-failed-tessages).
- **A tessage that the endpoint has given up sending:** it ran when the endpoint that the tessage was for came back no
  longer handling its type.
- **A tevent whose own type is gone, but not the type of the wrapper it was published in,** such as a wrapper of an
  interface it implements. It is sent as any other. One that was received is marked failed, as a tessage the endpoint can't
  deserialize.

## Tevents held for a required endpoint

An endpoint stores what it publishes for each [endpoint it requires](delivery-guarantees.md#required-endpoints) until it
discovers that endpoint. If the required endpoint will never come, release a version that no longer requires it. Then
delete what is held for it. First stop every process that runs the endpoint, whatever its version. For an endpoint named
`Orders`, in its domain database:

```sql
-- What is held, and for which endpoints.
SELECT EndpointId, COUNT(*) AS Tevents FROM Orders_OutboxHeldTevents GROUP BY EndpointId;

-- Deletes what is held for one of them, and leaves what is held for the others.
DELETE FROM Orders_OutboxTessageDispatching
WHERE EXISTS (SELECT 1 FROM Orders_OutboxHeldTevents h
              WHERE h.EndpointId = '6d1e4c8a-93b7-4f25-a0c8-7e5b2d9f3a16'
                AND h.EndpointId = Orders_OutboxTessageDispatching.EndpointId
                AND h.TessageId = Orders_OutboxTessageDispatching.TessageId);
DELETE FROM Orders_OutboxHeldTevents WHERE EndpointId = '6d1e4c8a-93b7-4f25-a0c8-7e5b2d9f3a16';
DELETE FROM Orders_OutboxTessages
WHERE NOT EXISTS (SELECT 1 FROM Orders_OutboxTessageDispatching d WHERE d.TessageId = Orders_OutboxTessages.TessageId);
```

## Hearing of failures: administration tevents

An endpoint publishes tevents about itself as things happen to it, for whoever administers it: *administration
tevents*. Only Compze publishes them. An endpoint declares their observers by overriding
`ObserveAdministrationTevents`:

[!code-csharp[](administration.cs#observing_administration_tevents)]

- **`ITessageHandlingAttemptFailed`:** an attempt to handle a tessage failed, and the inbox recorded it. Its handling is
  attempted again, or the tessage is marked failed. Published once, and not again after a restart.
- **`ITessageMarkedFailed`:** the inbox marked a tessage failed. Published once the mark has committed and the inbox has
  released the tessage, so a retry it prompts takes effect. Published again after each start of the endpoint, for each
  tessage still marked failed, so that a mark reaches its observers even when the process ended before it was published:
  an observer must handle the same mark more than once safely.
- **Typed by the tessage:** `ITessageHandlingAttemptFailed<TTessage>` and `ITessageMarkedFailed<TTessage>` come with the tessage
  itself, so that an observer of the marks of one kind of tommand gets only those. For a tevent, the tessage is the tevent
  itself. A tessage whose body can't be deserialized, or whose type is gone, comes only untyped.
- **`IAdministrationTeventsDropped`:** some administration tevents were dropped on their way. An observer that
  builds state from them reads from `EarliestDroppedAt`, passing it to `FailedTessagesMarkedSince` or
  `FailedTessagesOf<TTessage>`. The notice includes the original mark time of a dropped mark republished on restart.

Administration tevents are not application tevents, and are not observed with `ObserveTevents`:

- **They may report what rolled back.** A failed attempt's unit of work rolled back, and `ITessageHandlingAttemptFailed`
  reports it anyway. Application observers see committed facts only.
- **Publishing one never slows the handling it reports.** It is added to a bounded queue in memory, in constant time.
  Each observer has a bounded queue of its own, and gets its tevents one at a time, in order, off the handling's thread.
  What doesn't fit in a full queue is dropped, and the observers of `IAdministrationTeventsDropped` are notified.
- **No transaction.** Each call gets a fresh scope of the container, with no transaction.
- **Failures are reported, not retried.** A throwing observer's exception is reported through the endpoint's background
  exceptions, and the observer goes on with its next tevent.
- **Never handled.** Nothing handles an administration tevent in a transaction or through the inbox, so a failing
  observer can't block the endpoint it administers.
