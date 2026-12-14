using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;

using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.TessageBus._internal;
using Compze.Contracts;
using Compze.Threading;

namespace Compze.Tessaging._internal.SqlLayer;

interface ITessagingSqlLayer
{
   ///<summary>What the endpoint's domain database's engine says, by its own error codes, of a failure in a unit of work.<br/>
   /// Each engine's Tessaging SQL package contributes one, as a member of the set: an endpoint without a domain database has none.</summary>
   public interface IDomainDatabaseFailures
   {
      ///<summary>Whether <paramref name="failure"/>, or a failure it wraps, says the database rolled its transaction back as the victim<br/>
      /// of a deadlock: the same work, run again in a new transaction, can succeed.</summary>
      bool IsDeadlockVictim(Exception failure);
   }

   public interface IOutboxSqlLayer
   {
      ///<summary>Persists the tessage with one dispatching row per receiver, bound at save: a tevent's remembered subscribers,<br/>
      /// a tommand's one resolved receiver. Every tessage between a sender and a receiver thereby rides that pair's single<br/>
      /// ordered, receiver-deduped delivery stream — what makes exactly-once in-order hold by construction.<br/>
      /// Each dispatching row is assigned its <see cref="DeliveryStreamPosition"/> sequence number here, in the caller's save<br/>
      /// transaction, from the pair's counter row (<see cref="OutboxDeliveryStreamCountersSchemaStrings"/>) — whose lock<br/>
      /// serializes the pair's commits, so sequence order is commit order. Returns each receiver's assigned sequence number,<br/>
      /// which the commit hook hands the connection's delivery stream and the wire envelope carries to the receiver's inbox.</summary>
      Task<IReadOnlyDictionary<EndpointId, long>> SaveTessageAsync(OutboxTessageWithReceivers tessageWithReceivers, CancellationToken cancellationToken);

      ///<summary>The synchronous form of <see cref="SaveTessageAsync"/>, for a synchronous publish or send: the same rows, in the caller's<br/>
      /// save transaction, written by synchronous commands on the calling thread, each one statement.</summary>
      IReadOnlyDictionary<EndpointId, long> SaveTessage(OutboxTessageWithReceivers tessageWithReceivers);

      ///<summary>The declared predecessor for a delivery attempt of the dispatching row at <paramref name="sequenceNumber"/><br/>
      /// bound to <paramref name="receiverId"/>: the pair's largest lower sequence number that is still deliverable or already<br/>
      /// received — 0 when none, meaning the tessage leads its stream. Stranded rows are excluded: an unreceived stranded row<br/>
      /// awaits explicit resolution, so it will never reach the receiver —<br/>
      /// which admits a tessage exactly when its admission high-water mark equals this declared predecessor<br/>
      /// (see <see cref="DeliveryStreamPosition"/>). Computed fresh per delivery attempt, because stranding between attempts<br/>
      /// moves it.</summary>
      Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      Task<MarkAsReceivedResult> MarkAsReceivedAsync(TessageId tessageId, EndpointId endpointId);

      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/> as<br/>
      /// received, as the receiver said it is: the receiver admitted it before this endpoint recorded its delivery, and the stranding<br/>
      /// followed. Answers whether a stranded tessage there is recorded as received now, by this call or an earlier one: false when<br/>
      /// no stranded tessage is there.</summary>
      Task<bool> RecordTheStrandedTessageAtAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId endpointId, string failureReason, CancellationToken cancellationToken);

      ///<summary>The endpoint's recovery backlog: every tessage bound to <paramref name="endpointId"/> and not yet received,<br/>
      /// in the pair's delivery stream sequence order — which is commit order, so recovery re-establishes in-order delivery.<br/>
      /// Stranded tessages are excluded — a stranded tommand waits for explicit resolution<br/>
      /// (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>), never for delivery.</summary>
      Task<IReadOnlyList<UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded: kept and visible, but<br/>
      /// excluded from the recovery backlog — the fate of every undelivered tessage whose bound receiver's shrunk advertisement<br/>
      /// no longer serves its type. A stranded tessage awaits explicit resolution<br/>
      /// (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>). Runs in the caller's ambient transaction.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      //wip: the numbering of the counter-lock study, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md
      //   on its branch. A prototype, not for main.

      ///<summary>Locks the counter row of the stream to <paramref name="receiverId"/>, creating it if it has none, to the end of the<br/>
      /// caller's transaction, and answers the last sequence number it assigned.</summary>
      Task<long> LockTheCounterOfAsync(EndpointId receiverId, CancellationToken cancellationToken);

      ///<summary>Locks the counter row of <paramref name="receiverId"/> to the end of the caller's transaction if no other transaction<br/>
      /// holds its lock, and answers whether it did: it never waits. The row must exist.</summary>
      Task<bool> TryLockTheCounterOfAsync(EndpointId receiverId, CancellationToken cancellationToken);

      ///<summary>In one command, in the caller's transaction, a unit of work's: persists <paramref name="tessages"/>, each with one<br/>
      /// dispatching row per receiver and no sequence number, and then, unless another transaction holds the lock of the counter row<br/>
      /// <paramref name="numberingsLock"/>, which it never waits for, takes it and numbers the committed and the transaction's own rows<br/>
      /// that have no number, as <see cref="NumberInOneCommandAsync"/> does. Null when another transaction held the lock.</summary>
      Task<IReadOnlyList<(EndpointId ReceiverId, UndeliveredTessage Tessage)>?> SaveAndTryToNumberInOneCommandAsync(IReadOnlyList<OutboxTessageWithReceivers> tessages, EndpointId numberingsLock, int most, CancellationToken cancellationToken);

      ///<summary>In one command, in the caller's transaction: locks the counter row <paramref name="numberingsLock"/>, waiting for it, reads<br/>
      /// the bound, the highest write order among the committed, unstranded rows that have no sequence number, in a statement of its<br/>
      /// own, and then gives those whose write order is at most the bound the next numbers of their receivers' streams, in write order,<br/>
      /// at most <paramref name="most"/>, advancing the receivers' counters. Answers the rows it numbered, in write order.</summary>
      Task<IReadOnlyList<(EndpointId ReceiverId, UndeliveredTessage Tessage)>> NumberInOneCommandAsync(EndpointId numberingsLock, int most, CancellationToken cancellationToken);

      ///<summary>The highest write order, the tessage row's generated id, among the committed, unstranded dispatching rows that have no<br/>
      /// sequence number, whatever their receiver: 0 when there are none.</summary>
      Task<long> GetTheBoundOfTheUnnumberedAsync(CancellationToken cancellationToken);

      ///<summary>The committed, unstranded dispatching rows that have no sequence number, and whose write order is at most<br/>
      /// <paramref name="bound"/>, in write order, and a tessage's rows in the order of their receivers' ids, at most <paramref name="most"/>.</summary>
      Task<IReadOnlyList<(EndpointId ReceiverId, UndeliveredTessage Tessage)>> GetTheUnnumberedUpToAsync(long bound, int most, CancellationToken cancellationToken);

      ///<summary>Gives each of <paramref name="numbers"/>' tessages its sequence number in the stream to <paramref name="receiverId"/>, and<br/>
      /// sets the counter row's last assigned sequence number to <paramref name="lastAssigned"/>.</summary>
      Task NumberAsync(EndpointId receiverId, IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers, long lastAssigned, CancellationToken cancellationToken);

      Task InitAsync();
   }

   public enum MarkAsReceivedResult
   {
      Initial,
      WasAlreadyMarked
   }

   ///<summary>What inbox admission decided about an arriving tessage — see <see cref="IInboxSqlLayer.SaveTessageAsync"/>.</summary>
   public enum SaveTessageResult
   {
      ///<summary>Admitted: the tessage is the next in its pair's delivery stream and is now registered, awaiting handling.</summary>
      NewTessage,
      ///<summary>Already admitted earlier — a redelivery. The sender is acknowledged; nothing is registered or handled again.</summary>
      Duplicate,
      ///<summary>Refused: the tessage is ahead of its pair's delivery stream — its predecessor has not been admitted yet.<br/>
      /// The refusal travels back as the delivery's failure, and the sender's retry redelivers in order.</summary>
      RefusedAwaitingItsPredecessor
   }

   public interface IInboxSqlLayer : ITommandExecutionSqlLayer
   {
      //todo:urgent: The inbox table has no index on Status, so every query that picks its rows by status reads the whole table:
      //   the recovery scan at each start (GetUnHandledTessagesAsync), each page of the tessages marked failed
      //   (GetFailedTessagesAsync), and the telling again of the tessages marked failed at each start, which the
      //   administration bus's increment 1 adds. An index on Status and GeneratedId, in each of the four SQL layers' schemas,
      //   would serve them all (Magnus, 2026-11-28).
      //todo:urgent: Nothing ever deletes a row from the inbox table: a succeeded tessage's row stays for ever, so the table grows
      //   with every tessage the endpoint handles. Prune the succeeded rows. Admission tells a redelivery by its pair's
      //   high-water mark, not by the row, so they look safe to delete; check what else still reads them first
      //   (Magnus, 2026-11-28).

      ///<summary>Inbox admission: atomically admits the tessage iff it is the next in its pair's delivery stream — the pair's<br/>
      /// admission high-water mark (<see cref="InboxDeliveryStreamAdmissionsSchemaStrings"/>) must equal<br/>
      /// <paramref name="deliveryStreamPosition"/>'s declared predecessor — registering it durably in the same act.<br/>
      /// A tessage at or below the high-water mark is a redelivery, reported <see cref="SaveTessageResult.Duplicate"/>; one<br/>
      /// whose declared predecessor is not the mark is <see cref="SaveTessageResult.RefusedAwaitingItsPredecessor"/>.<br/>
      /// Advancing the high-water mark and inserting the row commit atomically, so exactly-once in-order admission holds by<br/>
      /// construction.</summary>
      Task<SaveTessageResult> SaveTessageAsync(TessageId tessageId, TypeId typeId, string serializedTessage, DeliveryStreamPosition deliveryStreamPosition);

      ///<summary>The pair's admission high-water mark: the sequence number of the last tessage admitted from<br/>
      /// <paramref name="senderEndpointId"/>'s delivery stream, 0 before the first.</summary>
      Task<long> GetLastAdmittedSequenceNumberAsync(EndpointId senderEndpointId, CancellationToken cancellationToken);

      ///<summary>Opens the endpoint's stream to itself, unless it is open already: the endpoint's own row of the admissions table<br/>
      /// (<see cref="InboxDeliveryStreamAdmissionsSchemaStrings"/>), with nothing admitted yet. Run at the inbox's start, while<br/>
      /// the endpoint's process lock is held, so that no two sends to the endpoint itself race to create the row.</summary>
      Task OpenTheStreamToItselfAsync(EndpointId endpointId);

      ///<summary>Admits a tessage the endpoint <paramref name="endpointId"/> sends itself, in the sender's ambient transaction, by<br/>
      /// synchronous commands on the calling thread, each one statement: advances the endpoint's stream to itself<br/>
      /// (<see cref="OpenTheStreamToItselfAsync"/>) by one and registers the tessage at that sequence number, awaiting handling, in the<br/>
      /// same act. The advance takes the row lock of the stream's admission row, held to the end of the sender's transaction, so the<br/>
      /// transactions that send to the endpoint itself commit one after another: sequence order, and the order of the inbox table's<br/>
      /// <see cref="InboxTessageDatabaseSchemaStrings.GeneratedId"/> that the recovery scan reads, are commit order. Called as the sender's<br/>
      /// transaction prepares to commit, so that the lock is held for its commit alone.</summary>
      void SaveTessageSentToItself(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId);

      ///<summary>The asynchronous form of <see cref="SaveTessageSentToItself"/>: the same advance and the same row, in the sender's<br/>
      /// transaction, called just before an asynchronous sender commits, so that the lock is held for its commit alone.</summary>
      Task SaveTessageSentToItselfAsync(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Claims the tessage's row for the caller's handling execution, exclusively: rides the caller's ambient<br/>
      /// handling transaction, taking a row-level claim held to its end, so the claim and the handler's work commit or roll<br/>
      /// back as one. Waits for any writer before checking <see cref="InboxTessageDatabaseSchemaStrings.Status"/>.
      /// Returns false once handling has finished. A locked row whose writer rolls back remains available to claim.</summary>
      Task<bool> TryClaimForHandlingAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>The inbox's recovery backlog: every admitted tessage whose handling has not finished — status still<br/>
      /// UnHandled — in admission order (the inbox table's monotonic <see cref="InboxTessageDatabaseSchemaStrings.GeneratedId"/>;<br/>
      /// per pair that is stream order, since the admission gate serializes a pair's admissions). A hard crash between a<br/>
      /// tessage's admission and its handler-commit leaves exactly these rows, with no redelivery coming — the sender was<br/>
      /// acknowledged at admission — so the recovery scan at endpoint start re-enqueues them for handling.<br/>
      /// It waits for writers on those rows before reading their status and failed tries. An earlier process may have lost the reply to its commit.</summary>
      Task<IReadOnlyList<UnHandledTessage>> GetUnHandledTessagesAsync(CancellationToken cancellationToken);

      Task<int> MarkAsSucceededAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>Records a failed try of the tessage's handling: one more failure counted, the exception it failed with, and<br/>
      /// <paramref name="failingTime"/>, how long its handling has now been failing, which the recovery scan hands back after a<br/>
      /// restart (<see cref="UnHandledTessage.FailingTime"/>). Runs in its own transaction: the handling transaction it records<br/>
      /// the failure of has ended. Returns zero if handling already committed and its acknowledgement was lost.</summary>
      Task<int> RecordFailedTryAsync(TessageId tessageId, string exceptionStackTrace, string exceptionMessage, string exceptionType, TimeSpan failingTime, CancellationToken cancellationToken);

      ///<summary>Marks the tessage failed: its retry policy gave up on it, and it isn't handled again until it is retried<br/>
      /// (<see cref="TryMarkForRetryAsync"/>). Records <paramref name="markedFailedUtc"/>, when it was marked, for administration<br/>
      /// to show.</summary>
      Task<int> MarkAsFailedAsync(TessageId tessageId, TypeId storedType, TypeId? wrappedTeventType, DateTime markedFailedUtc, CancellationToken cancellationToken);

      ///<summary>The failed rows selected by <paramref name="query"/>, oldest mark first and ties in admission order.</summary>
      Task<IReadOnlyList<FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken);

      ///<summary>Makes a tessage marked failed unhandled again, for a retry: its status UnHandled, its mark time cleared, and its<br/>
      /// failing time back to zero, so that its retry policy starts over. Its count of failed tries and its last exception<br/>
      /// stay, for administration to show, until its next failed try replaces them. Answers the tessage, for the inbox to<br/>
      /// enqueue, only to the call that changed the row: null for a tessage that isn't marked failed, such as one retried<br/>
      /// already.</summary>
      Task<UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken);

      Task InitAsync(bool includeUnhandledTypes = true);
   }

   ///<summary>The peer registry's persistence: the endpoint's durable memory of its peers and their last-known advertisements<br/>
   /// (see <see cref="IPeerRegistry"/> and <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
   public interface IPeerRegistrySqlLayer
   {
      ///<summary>Replaces <paramref name="peerId"/>'s stored advertisement wholesale — creating the peer on first contact.<br/>
      /// The caller runs it inside its own transaction, so a reader never sees a half-replaced advertisement.</summary>
      Task SaveAdvertisementAsync(EndpointId peerId, IReadOnlySet<string> handledTessageTypes, CancellationToken cancellationToken);

      ///<summary>Every remembered peer, with its stored advertisement.</summary>
      Task<IReadOnlyList<PersistedPeer>> GetPeersAsync(CancellationToken cancellationToken);

      Task InitAsync();
   }

   ///<summary>One remembered peer as persisted: its identity and its last-known advertisement.</summary>
   public class PersistedPeer(EndpointId id, IReadOnlySet<string> handledTessageTypes)
   {
      public EndpointId Id { get; } = id;

      //todo: We seem to always serialize and persist TypeIds as nothing more than strings. We should have a value type for this.
      ///<summary>The canonical type-id strings of the remotable tessage types the peer advertised — the same strings its<br/>
      /// <see cref="EndpointInformation.HandledTessageTypes"/> carries on the wire.</summary>
      public IReadOnlySet<string> HandledTessageTypes { get; } = handledTessageTypes;
   }

   public class OutboxTessageWithReceivers(string serializedTessage, TypeId typeId, TessageId tessageId, IEnumerable<EndpointId> receiverEndpointIds)
   {
      internal string SerializedTessage { get; } = serializedTessage;
      internal TypeId TypeId { get; } = typeId;
      internal TessageId TessageId { get; } = tessageId;

      ///<summary>The bound receivers, in one deterministic order (by <see cref="EndpointId"/>): every save locks its receivers'<br/>
      /// delivery stream counter rows in this order, so two concurrent saves to overlapping receiver sets can never deadlock<br/>
      /// on each other's counter rows.</summary>
      internal IReadOnlyList<EndpointId> ReceiverEndpointIds { get; } = [.. receiverEndpointIds.OrderBy(endpointId => endpointId.Value)];
   }

   ///<summary>One tessage the outbox still owes delivery of, as loaded into a connection's recovery backlog: exactly what<br/>
   /// re-enqueueing needs — identity for dedup, the tessage's sequence number in the pair's delivery stream, type for<br/>
   /// deserialization, and the serialized body.</summary>
   public class UndeliveredTessage(TessageId tessageId, long? deliveryStreamSequenceNumber, TypeId typeId, string serializedTessage)
   {
      internal TessageId TessageId { get; } = tessageId;
      ///<summary>Null for a row the delivery stream has not numbered yet.</summary>
      internal long? DeliveryStreamSequenceNumber { get; } = deliveryStreamSequenceNumber;
      internal TypeId TypeId { get; } = typeId;
      internal string SerializedTessage { get; } = serializedTessage;
   }

   ///<summary>One tessage the inbox admitted but whose handling has not finished, as loaded by the recovery scan at endpoint<br/>
   /// start (see <see cref="IInboxSqlLayer.GetUnHandledTessagesAsync"/>), or made unhandled again by a retry (see<br/>
   /// <see cref="IInboxSqlLayer.TryMarkForRetryAsync"/>): exactly what enqueueing for handling needs — identity, sender, type<br/>
   /// for deserialization, the serialized body, and how its handling has failed so far.</summary>
   public class UnHandledTessage(TessageId tessageId, EndpointId senderEndpointId, TypeId typeId, string serializedTessage, int failedTries, TimeSpan failingTime)
   {
      internal TessageId TessageId { get; } = tessageId;

      ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
      internal EndpointId SenderEndpointId { get; } = senderEndpointId;

      internal TypeId TypeId { get; } = typeId;
      internal string SerializedTessage { get; } = serializedTessage;

      ///<summary>How many tries of the tessage's handling the endpoint's earlier processes recorded as failed, those before a<br/>
      /// retry included (<see cref="InboxTessageDatabaseSchemaStrings.ExceptionCount"/>).</summary>
      internal int FailedTries { get; } = failedTries;

      ///<summary>How long the tessage's handling had been failing when the endpoint's previous process last recorded a failed<br/>
      /// try: zero for a tessage no try of which has failed, and for a retried one. Its retries go on from there.</summary>
      internal TimeSpan FailingTime { get; } = failingTime;
   }

   ///<summary>One tessage the inbox marked failed, as administration lists it (see<br/>
   /// <see cref="IInboxSqlLayer.GetFailedTessagesAsync"/>): what it is, who sent it, how its handling failed, and when it was<br/>
   /// marked.</summary>
   public class FailedTessage(long generatedId, TessageId tessageId, EndpointId senderEndpointId, InboxTessageTypes types, int storedTypeId, int? wrappedTypeId, string serializedTessage, int failedTries, TimeSpan failingTime, DateTime markedFailedUtc, string exceptionType, string exceptionMessage, string exceptionStackTrace)
   {
      ///<summary>The tessage's place in the inbox table (<see cref="InboxTessageDatabaseSchemaStrings.GeneratedId"/>): where the<br/>
      /// next page of tessages marked failed starts after.</summary>
      internal long GeneratedId { get; } = generatedId;

      internal TessageId TessageId { get; } = tessageId;

      ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
      internal EndpointId SenderEndpointId { get; } = senderEndpointId;

      readonly InboxTessageTypes _types = types;
      readonly int _storedTypeId = storedTypeId;
      readonly int? _wrappedTypeId = wrappedTypeId;

      internal TypeId TypeId => _types.StoredType(_storedTypeId);
      internal Type? ApplicationType => _types.ApplicationType(_storedTypeId, _wrappedTypeId);

      ///<summary>Reads the stored body with the endpoint's serializer and the same identity check as inbox handling.<br/>
      /// Returns the validated inner tevent when the body is a publisher wrapper.</summary>
      internal ITessage DeserializeApplicationTessage(ITypeMap typeMap, ITessagingSerializer serializer)
      {
         var incoming = new TransportTessage.InComing(SerializedTessage, TypeId.CanonicalString, TessageId, typeMap, serializer);
         incoming.DeserializeTessageAndCacheForNextCall();
         return incoming.DeserializedApplicationTessage._assert().NotNull();
      }

      internal string SerializedTessage { get; } = serializedTessage;

      ///<summary>How many tries of the tessage's handling failed, those of the endpoint's earlier processes included.</summary>
      internal int FailedTries { get; } = failedTries;

      ///<summary>How long the tessage's handling had been failing when its retry policy gave up on it.</summary>
      internal TimeSpan FailingTime { get; } = failingTime;

      internal DateTime MarkedFailedUtc { get; } = markedFailedUtc;

      ///<summary>The full name of the type of the exception the last failed try failed with.</summary>
      internal string ExceptionType { get; } = exceptionType;

      internal string ExceptionMessage { get; } = exceptionMessage;
      internal string ExceptionStackTrace { get; } = exceptionStackTrace;
   }

   ///<summary>The endpoint catalog's persistence: the one shared, unprefixed table every domain database carries — each<br/>
   /// endpoint's name, <see cref="EndpointId"/> and creation time — and the endpoint's process lock. It is what enforces name uniqueness<br/>
   /// and, through <see cref="TryTakeProcessLockAsync"/>, the one-process-per-endpoint rule, and what tells administration which endpoints<br/>
   /// inhabit the database.</summary>
   ///<remarks>The process lock is one of the domain database's process locks, which the database package of each engine provides:<br/>
   /// exclusivity a live holder holds — a database session of its own — never a time-bounded<br/>
   /// lease, so no pause, however long, can lose it, and a dead process's lock is released by the infrastructure, so a restart after a<br/>
   /// crash claims the endpoint immediately. Taking it records its holder in the database, which<br/>
   /// <see cref="ProcessLockHolderAsync"/> reads for the loud startup refusal; the lock itself is the enforcement.</remarks>
   public interface IEndpointCatalogSqlLayer
   {
      Task<EndpointCatalogEntry?> GetEntryByNameAsync(string endpointName);
      Task<EndpointCatalogEntry?> GetEntryByEndpointIdAsync(EndpointId endpointId);

      ///<summary>Creates the endpoint's catalog entry. False when an entry under <paramref name="endpointName"/> already<br/>
      /// exists, including one a racing process created this instant.</summary>
      Task<bool> TryInsertEntryAsync(string endpointName, EndpointId endpointId, DateTime utcNow);

      ///<summary>Takes the domain database's process lock named <paramref name="lockName"/> for <paramref name="purpose"/> iff no other<br/>
      /// live process holds it, recording this process as its holder in the same act. Null when another live process holds it — the<br/>
      /// claim is refused immediately: the holder holding proves it alive, so there is nothing to wait for. Disposing the<br/>
      /// returned hold releases the lock for the endpoint's next process; the holding process dying releases it too, through<br/>
      /// the infrastructure. <paramref name="onLockLostWhileHeld"/> reports the one way the lock can be lost without being<br/>
      /// released: the holding database session dying under a live holder — the domain database unreachable from this process.</summary>
      Task<IAsyncDisposable?> TryTakeProcessLockAsync(string lockName, string purpose, Action<Exception> onLockLostWhileHeld);

      ///<summary>As <see cref="TryTakeProcessLockAsync"/>, but when another live process holds the lock, asks it to hand the lock over,<br/>
      /// and waits at most <paramref name="waitingAtMost"/> for it: refused when it still holds the lock by then. The ask is the lock's<br/>
      /// asking lock, a process lock of its own beside it, which this process holds while it waits, and which<br/>
      /// <see cref="WhoAsksForTheProcessLockAsync"/> finds. While another process asks, this one waits for that ask to end before it<br/>
      /// asks, within the same wait. <paramref name="cancellationToken"/> cancels the wait.</summary>
      Task<ProcessLockAskingTake> TryTakeProcessLockAskingItsHolderAsync(string lockName, string purpose, WaitTimeout waitingAtMost, Action<Exception> onLockLostWhileHeld, CancellationToken cancellationToken);

      ///<summary>Who asks for the process lock named <paramref name="lockName"/>, with <see cref="TryTakeProcessLockAskingItsHolderAsync"/>:<br/>
      /// what for, which process, on which machine, and since when. Null when none asks. Takes nothing. <paramref name="cancellationToken"/><br/>
      /// cuts the look short, its connection's opening and its statements included.</summary>
      Task<string?> WhoAsksForTheProcessLockAsync(string lockName, CancellationToken cancellationToken);

      ///<summary>Who last recorded itself as the holder of the process lock named <paramref name="lockName"/>, as it took it: what for, which<br/>
      /// process, on which machine, and since when. Read when a claim is refused, which means the lock is held, so it names the live<br/>
      /// holder; null when that holder took the lock this instant and hasn't recorded itself yet, or when its record is gone, as with a<br/>
      /// database emptied while it held the lock.</summary>
      Task<string?> ProcessLockHolderAsync(string lockName);

      ///<summary>The domain database the process locks are in, and its server, as a connection to it names them, such as<br/>
      /// <c>Orders on server DBSERVER1</c>: for a refused claim to name, so that whoever reads the refusal can go straight to that server's<br/>
      /// live locks. Read when a claim is refused.</summary>
      Task<string> TheDatabaseAsync();

      Task InitAsync();

      //todo: Removing an endpoint's storage = dropping its prefixed table-set and deleting its catalog entry (refused while
      //its process lock is held). Part of the future administration design - see
      //src/Compze.Tessaging/dev_docs/WIP/peer-administration.md - and awaits its first consumer.
   }

   ///<summary>How a take of a process lock that asks its holder to hand it over ended<br/>
   /// (<see cref="IEndpointCatalogSqlLayer.TryTakeProcessLockAskingItsHolderAsync"/>): with the lock held (<see cref="Hold"/>), or refused,<br/>
   /// either once it had asked the holder for <see cref="TimeItAsked"/>, or without ever asking, as another process asked for the lock all<br/>
   /// the time it waited.</summary>
   public class ProcessLockAskingTake(IAsyncDisposable? hold, TimeSpan? timeItAsked)
   {
      ///<summary>The hold of the lock: null when the take was refused. Disposing it releases the lock.</summary>
      internal IAsyncDisposable? Hold { get; } = hold;

      ///<summary>How long the take asked the lock's holder to hand it over before it was refused: null when it took the lock, or never asked.</summary>
      internal TimeSpan? TimeItAsked { get; } = timeItAsked;
   }

   ///<summary>One endpoint's row in the domain database's endpoint catalog: its name and identity (see <see cref="IEndpointCatalogSqlLayer"/>).</summary>
   public class EndpointCatalogEntry(string endpointName, EndpointId endpointId)
   {
      public string EndpointName { get; } = endpointName;
      internal EndpointId EndpointId { get; } = endpointId;
   }

   public static class EndpointCatalogDatabaseSchemaStrings
   {
      ///<summary>The catalog is domain-level data about the endpoints, inherently shared — the one deliberately unprefixed<br/>
      /// Tessaging table, unlike the per-endpoint table-sets (<see cref="EndpointTableSet"/>).</summary>
      internal const string TableName = "EndpointCatalog";

      public const string EndpointName = nameof(EndpointName);
      public const string EndpointId = nameof(EndpointId);
      public const string CreatedUtc = nameof(CreatedUtc);
   }

   public static class InboxTessageDatabaseSchemaStrings
   {
      public const string GeneratedId = nameof(GeneratedId);
      public const string TypeId = nameof(TypeId);
      public const string TessageId = nameof(TessageId);
      public const string SenderEndpointId = nameof(SenderEndpointId);
      public const string DeliveryStreamSequenceNumber = nameof(DeliveryStreamSequenceNumber);
      public const string Body = nameof(Body);
      public const string Status = nameof(Status);
      public const string ExceptionCount = nameof(ExceptionCount);
      public const string ExceptionMessage = nameof(ExceptionMessage);
      public const string ExceptionType = nameof(ExceptionType);
      public const string ExceptionStackTrace = nameof(ExceptionStackTrace);
      public const string FailingTimeMilliseconds = nameof(FailingTimeMilliseconds);
      public const string MarkedFailedUtc = nameof(MarkedFailedUtc);
      public const string FailedWrappedTeventTypeId = nameof(FailedWrappedTeventTypeId);
   }

   ///<summary>The inbox's per-sender admission high-water marks: one row per sender peer, holding the sequence number of the<br/>
   /// last tessage admitted from that pair's delivery stream. The inbox admits a tessage exactly when the mark equals<br/>
   /// the tessage's declared predecessor (see <see cref="DeliveryStreamPosition"/>), first contact starting from a declared<br/>
   /// predecessor of 0 — see <see cref="IInboxSqlLayer.SaveTessageAsync"/>.</summary>
   public static class InboxDeliveryStreamAdmissionsSchemaStrings
   {
      public const string SenderEndpointId = nameof(SenderEndpointId);
      public const string LastAdmittedSequenceNumber = nameof(LastAdmittedSequenceNumber);
   }

   public static class OutboxTessagesDatabaseSchemaStrings
   {
      public const string GeneratedId = nameof(GeneratedId);
      public const string TypeId = nameof(TypeId);
      public const string TessageId = nameof(TessageId);
      public const string SerializedTessage = nameof(SerializedTessage);
   }

   public static class OutboxTessageDispatchingTableSchemaStrings
   {
      public const string TessageId = nameof(TessageId);
      public const string EndpointId = nameof(EndpointId);
      public const string DeliveryStreamSequenceNumber = nameof(DeliveryStreamSequenceNumber);
      public const string IsReceived = nameof(IsReceived);
      public const string IsStranded = nameof(IsStranded);
      public const string RetryCount = nameof(RetryCount);
      public const string LastAttemptTime = nameof(LastAttemptTime);
      public const string FailureReason = nameof(FailureReason);
   }

   ///<summary>The outbox's per-receiver delivery stream counters: one row per receiver peer, holding the last sequence number<br/>
   /// assigned in that pair's delivery stream. <see cref="IOutboxSqlLayer.SaveTessageAsync"/> increments it inside the save<br/>
   /// transaction to assign each dispatching row its <see cref="OutboxTessageDispatchingTableSchemaStrings.DeliveryStreamSequenceNumber"/>;<br/>
   /// the counter row's lock is what serializes the pair's commits, making sequence order commit order.</summary>
   public static class OutboxDeliveryStreamCountersSchemaStrings
   {
      public const string EndpointId = nameof(EndpointId);
      public const string LastAssignedSequenceNumber = nameof(LastAssignedSequenceNumber);
   }

   public static class PeersDatabaseSchemaStrings
   {
      public const string EndpointId = nameof(EndpointId);
   }

   public static class PeerHandledTessageTypesDatabaseSchemaStrings
   {
      public const string EndpointId = nameof(EndpointId);
      public const string HandledTessageType = nameof(HandledTessageType);
   }
}
