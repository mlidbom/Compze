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
      string Engine { get; }

      ///<summary>Whether <paramref name="failure"/>, or a failure it wraps, says the database rolled its transaction back as the victim<br/>
      /// of a deadlock: the same work, run again in a new transaction, can succeed.</summary>
      bool IsDeadlockVictim(Exception failure);
   }

   public interface IOutboxSqlLayer
   {
      ///<summary>Persists the tessage with one dispatching row per receiver, bound at save: a tevent's remembered subscribers,<br/>
      /// a tommand's one resolved receiver. Every tessage between a sender and a receiver thereby rides that pair's single<br/>
      /// ordered, receiver-deduped delivery stream — what makes exactly-once in-order hold by construction.<br/>
      /// The rows have no <see cref="DeliveryStreamPosition"/> sequence number: the outbox's numbering gives them theirs once the<br/>
      /// caller's transaction has committed (<see cref="NumberAsync"/>). So the save takes no lock that another save waits for.</summary>
      Task SaveTessageAsync(OutboxTessageWithReceivers tessageWithReceivers, CancellationToken cancellationToken);

      ///<summary>The synchronous form of <see cref="SaveTessageAsync"/>, for a synchronous publish or send: the same rows, in the caller's<br/>
      /// save transaction, written by synchronous commands on the calling thread, each one statement.</summary>
      void SaveTessage(OutboxTessageWithReceivers tessageWithReceivers);

      ///<summary>The declared predecessor for a delivery attempt of the dispatching row at <paramref name="sequenceNumber"/><br/>
      /// bound to <paramref name="receiverId"/>: the pair's largest lower sequence number that is still deliverable or already<br/>
      /// received — 0 when none, meaning the tessage leads its stream. Stranded rows are excluded: an unreceived stranded row<br/>
      /// awaits explicit resolution, so it will never reach the receiver —<br/>
      /// which admits a tessage exactly when its admission high-water mark equals this declared predecessor<br/>
      /// (see <see cref="DeliveryStreamPosition"/>). Computed fresh per delivery attempt, because stranding between attempts<br/>
      /// moves it.</summary>
      Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      ///<summary>Marks exactly the acknowledged dispatching rows of <paramref name="endpointId"/> in one update.<br/>
      /// Returns how many were newly marked. A replacement connection may already have marked some of them.</summary>
      Task<int> MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId endpointId);

      ///<summary>At most <paramref name="most"/> of the tessages received by <paramref name="receiverId"/> that no delivery's declared<br/>
      /// predecessor (<see cref="GetDeliveryStreamPredecessorSequenceNumberAsync"/>) can need any more, for the outbox to forget<br/>
      /// (<see cref="ForgetAsync"/>): the pair's unstranded received rows below its floor. The floor is the pair's last received sequence<br/>
      /// number below its first unreceived one, stranded or not, or its last received one when none is unreceived. A plain read, which<br/>
      /// takes no lock.</summary>
      ///<remarks>A forgotten row is never a declared predecessor, so forgetting changes no delivery. Every unreceived row is above the<br/>
      /// floor, and so is every row the outbox's numbering numbers later, so the floor's row, received and kept, is below each of them:<br/>
      /// their declared predecessor is the floor or above it. A received row's delivery may still be under way, and its declared<br/>
      /// predecessor be lower than it was, but the receiver has admitted it already, and tells a replay by its high-water mark alone.<br/>
      /// Rows only move from unreceived to received, never back, so what this read finds stays forgettable until it is forgotten.</remarks>
      Task<IReadOnlyList<TessageId>> GetTheReceivedTessagesNoPredecessorNeedsAsync(EndpointId receiverId, int most, CancellationToken cancellationToken);

      ///<summary>In the caller's transaction, deletes the received, unstranded dispatching rows of <paramref name="tessageIds"/> bound to<br/>
      /// <paramref name="receiverId"/>, and the tessage rows no receiver's dispatching row is left for. It locks those tessage rows<br/>
      /// first, so that of two receivers' rows of one tessage forgotten at once, the second to be deleted finds the first gone, and<br/>
      /// deletes the tessage row too.</summary>
      Task ForgetAsync(EndpointId receiverId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/> as<br/>
      /// received, as the receiver said it is: the receiver admitted it before this endpoint recorded its delivery, and the stranding<br/>
      /// followed. Answers whether a stranded tessage there is recorded as received now, by this call or an earlier one: false when<br/>
      /// no stranded tessage is there.</summary>
      Task<bool> RecordTheStrandedTessageAtAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId endpointId, string failureReason, DateTime lastAttemptUtc, CancellationToken cancellationToken);

      ///<summary>Every tessage bound to <paramref name="endpointId"/> and not yet received: those the outbox's numbering has numbered,<br/>
      /// the endpoint's recovery backlog, in the pair's delivery stream sequence order, so that recovery re-establishes in-order<br/>
      /// delivery; and those it has yet to number, with no sequence number. Stranded tessages are excluded — a stranded tommand<br/>
      /// waits for explicit resolution (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>), never for delivery.</summary>
      Task<IReadOnlyList<UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded: kept and visible, but<br/>
      /// excluded from the recovery backlog — the fate of every undelivered tessage whose bound receiver's shrunk advertisement<br/>
      /// no longer serves its type. A stranded tessage awaits explicit resolution<br/>
      /// (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>). Runs in the caller's ambient transaction.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Locks the counter row of the stream to <paramref name="receiverId"/>, creating it if it has none, to the end of the<br/>
      /// caller's transaction, and answers the last sequence number it assigned. A round of the outbox's numbering locks the counters<br/>
      /// it advances; saves never do.</summary>
      Task<long> LockTheCounterOfAsync(EndpointId receiverId, CancellationToken cancellationToken);

      ///<summary>The highest write order, the tessage row's generated id, among the committed, unstranded dispatching rows that have no<br/>
      /// sequence number, whatever their receiver: 0 when there are none. A round reads it in a statement of its own, before it reads<br/>
      /// the rows up to it, so that a unit of work that committed before another wrote its rows is numbered no later than that one:<br/>
      /// it had committed before the bound's row was written, so the read of the rows sees it.</summary>
      Task<long> GetTheBoundOfTheUnnumberedAsync(CancellationToken cancellationToken);

      ///<summary>The committed, unstranded dispatching rows that have no sequence number, and whose write order is at most<br/>
      /// <paramref name="bound"/>, in write order, and a tessage's rows in the order of their receivers' ids, at most <paramref name="most"/>.</summary>
      Task<IReadOnlyList<UnnumberedTessage>> GetTheUnnumberedUpToAsync(long bound, int most, CancellationToken cancellationToken);

      ///<summary>Gives each of <paramref name="numbers"/>' tessages its sequence number in the stream to <paramref name="receiverId"/>, and<br/>
      /// sets the counter row's last assigned sequence number to <paramref name="lastAssigned"/>.</summary>
      Task NumberAsync(EndpointId receiverId, IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers, long lastAssigned, CancellationToken cancellationToken);

      Task InitAsync();
   }

   ///<summary>The inbox's persistence: one row for each admitted tessage, from its admission until the unit of work that handles it<br/>
   /// deletes it (<see cref="ForgetHandledAsync"/>), or, for one its retry policy gave up on, until administration retries it.<br/>
   /// So the inbox table holds only what the endpoint still owes handling, and what is marked failed. Admission tells a<br/>
   /// redelivery by its pair's high-water mark (<see cref="InboxDeliveryStreamAdmissionsSchemaStrings"/>), never by a row.</summary>
   public interface IInboxSqlLayer : ITommandExecutionSqlLayer
   {
      ///<summary>In one command, lock the sender's high-water mark, admit the new suffix of <paramref name="batch"/> and<br/>
      /// advance to its last position. First contact starts at zero. A replay or a refusal leaves the mark unchanged.<br/>
      /// Insert in stream order so recovery by generated id preserves that order. Check the result with<br/>
      /// <see cref="InboxBatch.VerifyAdmission"/> before committing.</summary>
      Task<InboxBatch.Admission> AdmitAsync(InboxBatch batch);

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
      /// Returns false once handling has finished: the row is gone, or marked failed. A locked row whose writer rolls back remains<br/>
      /// available to claim.</summary>
      Task<bool> TryClaimForHandlingAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>The inbox's recovery backlog: every admitted tessage whose handling has not finished — status still<br/>
      /// UnHandled — in admission order (the inbox table's monotonic <see cref="InboxTessageDatabaseSchemaStrings.GeneratedId"/>;<br/>
      /// per pair that is stream order, since the admission gate serializes a pair's admissions). A hard crash between a<br/>
      /// tessage's admission and its handler-commit leaves exactly these rows, with no redelivery coming — the sender was<br/>
      /// acknowledged at admission — so the recovery scan at endpoint start re-enqueues them for handling.<br/>
      /// It waits for writers on those rows before reading their status and failed tries. An earlier process may have lost the reply to its commit.</summary>
      Task<IReadOnlyList<UnHandledTessage>> GetUnHandledTessagesAsync(CancellationToken cancellationToken);

      ///<summary>Deletes the row of the tessage, handled, in the ambient transaction of the unit of work that handled it, so that the<br/>
      /// row is gone exactly when the handler's work commits. Nothing reads a handled tessage's row again: a redelivery is told by<br/>
      /// its pair's high-water mark. Returns the number of rows deleted: zero when the row isn't unhandled any more.</summary>
      Task<int> ForgetHandledAsync(TessageId tessageId, CancellationToken cancellationToken);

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

      ///<summary>The bound receivers.</summary>
      internal IReadOnlyList<EndpointId> ReceiverEndpointIds { get; } = [.. receiverEndpointIds];
   }

   ///<summary>One tessage the outbox still owes delivery of, as loaded into a connection's recovery backlog: exactly what<br/>
   /// re-enqueueing needs — identity for dedup, the tessage's sequence number in the pair's delivery stream, type for<br/>
   /// deserialization, and the serialized body.</summary>
   public class UndeliveredTessage(TessageId tessageId, long? deliveryStreamSequenceNumber, TypeId typeId, string serializedTessage)
   {
      internal TessageId TessageId { get; } = tessageId;
      ///<summary>Null for a row the outbox's numbering has yet to number.</summary>
      internal long? DeliveryStreamSequenceNumber { get; } = deliveryStreamSequenceNumber;
      internal TypeId TypeId { get; } = typeId;
      internal string SerializedTessage { get; } = serializedTessage;
   }

   ///<summary>One committed dispatching row the outbox's numbering has yet to number: the tessage, and the receiver it is bound to.</summary>
   public class UnnumberedTessage(EndpointId receiverId, TessageId tessageId, TypeId typeId, string serializedTessage)
   {
      internal EndpointId ReceiverId { get; } = receiverId;
      internal TessageId TessageId { get; } = tessageId;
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
      internal ITessage DeserializeApplicationTessage(ITypeMap typeMap, TessagingSerializer serializer)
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
      ///<summary>Every endpoint in the catalog: each endpoint that has ever joined the domain database.</summary>
      Task<IReadOnlyList<EndpointCatalogEntry>> GetEntriesAsync();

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

      public const string EndpointName = "EndpointName"; //Not nameof so that code refactoring does not break storage
      public const string EndpointId = "EndpointId"; //Not nameof so that code refactoring does not break storage
      public const string CreatedUtc = "CreatedUtc"; //Not nameof so that code refactoring does not break storage
   }

   public static class InboxTessageDatabaseSchemaStrings
   {
      public const string GeneratedId = "GeneratedId"; //Not nameof so that code refactoring does not break storage
      public const string TypeId = "TypeId"; //Not nameof so that code refactoring does not break storage
      public const string TessageId = "TessageId"; //Not nameof so that code refactoring does not break storage
      public const string SenderEndpointId = "SenderEndpointId"; //Not nameof so that code refactoring does not break storage
      public const string DeliveryStreamSequenceNumber = "DeliveryStreamSequenceNumber"; //Not nameof so that code refactoring does not break storage
      public const string Body = "Body"; //Not nameof so that code refactoring does not break storage
      public const string Status = "Status"; //Not nameof so that code refactoring does not break storage
      public const string ExceptionCount = "ExceptionCount"; //Not nameof so that code refactoring does not break storage
      public const string ExceptionMessage = "ExceptionMessage"; //Not nameof so that code refactoring does not break storage
      public const string ExceptionType = "ExceptionType"; //Not nameof so that code refactoring does not break storage
      public const string ExceptionStackTrace = "ExceptionStackTrace"; //Not nameof so that code refactoring does not break storage
      public const string FailingTimeMilliseconds = "FailingTimeMilliseconds"; //Not nameof so that code refactoring does not break storage
      public const string MarkedFailedUtc = "MarkedFailedUtc"; //Not nameof so that code refactoring does not break storage
      public const string FailedWrappedTeventTypeId = "FailedWrappedTeventTypeId"; //Not nameof so that code refactoring does not break storage

      //review-naming: the six columns of an at-least-once tommand's attempt, proposed on the topic "Tommand attempts: columns instead of JSON".
      public const string AttemptNumber = "AttemptNumber"; //Not nameof so that code refactoring does not break storage
      public const string AttemptGeneration = "AttemptGeneration"; //Not nameof so that code refactoring does not break storage
      public const string AttemptPhase = "AttemptPhase"; //Not nameof so that code refactoring does not break storage
      public const string RetryDueUtc = "RetryDueUtc"; //Not nameof so that code refactoring does not break storage
      public const string LastFailureUtc = "LastFailureUtc"; //Not nameof so that code refactoring does not break storage
      public const string LastFailureWasTimeout = "LastFailureWasTimeout"; //Not nameof so that code refactoring does not break storage
   }

   ///<summary>The columns of the endpoint's one row of <see cref="EndpointTableSet.TommandRunnerOwnership"/>, which store its<br/>
   /// <see cref="TessageBus._internal.AtLeastOnce.TommandRunnerOwnershipState"/>.</summary>
   public static class TommandRunnerOwnershipSchemaStrings
   {
      ///<summary>The key of the table's one row, which is always 1.</summary>
      public const string Slot = "Slot"; //Not nameof so that code refactoring does not break storage
      public const string StoreId = "StoreId"; //Not nameof so that code refactoring does not break storage
      public const string LockDomainId = "LockDomainId"; //Not nameof so that code refactoring does not break storage
      public const string Generation = "Generation"; //Not nameof so that code refactoring does not break storage
      public const string Location = "Location"; //Not nameof so that code refactoring does not break storage
      public const string MachineId = "MachineId"; //Not nameof so that code refactoring does not break storage
   }

   ///<summary>The inbox's per-sender admission high-water marks: one row per sender peer, holding the sequence number of the<br/>
   /// last tessage admitted from that pair's delivery stream. The inbox admits a tessage exactly when the mark equals<br/>
   /// the tessage's declared predecessor (see <see cref="DeliveryStreamPosition"/>), first contact starting from a declared<br/>
   /// predecessor of 0 — see <see cref="IInboxSqlLayer.AdmitAsync"/>.</summary>
   public static class InboxDeliveryStreamAdmissionsSchemaStrings
   {
      public const string SenderEndpointId = "SenderEndpointId"; //Not nameof so that code refactoring does not break storage
      public const string LastAdmittedSequenceNumber = "LastAdmittedSequenceNumber"; //Not nameof so that code refactoring does not break storage
   }

   public static class OutboxTessagesDatabaseSchemaStrings
   {
      public const string GeneratedId = "GeneratedId"; //Not nameof so that code refactoring does not break storage
      public const string TypeId = "TypeId"; //Not nameof so that code refactoring does not break storage
      public const string TessageId = "TessageId"; //Not nameof so that code refactoring does not break storage
      public const string SerializedTessage = "SerializedTessage"; //Not nameof so that code refactoring does not break storage
   }

   public static class OutboxTessageDispatchingTableSchemaStrings
   {
      public const string TessageId = "TessageId"; //Not nameof so that code refactoring does not break storage
      public const string EndpointId = "EndpointId"; //Not nameof so that code refactoring does not break storage
      public const string DeliveryStreamSequenceNumber = "DeliveryStreamSequenceNumber"; //Not nameof so that code refactoring does not break storage
      public const string IsReceived = "IsReceived"; //Not nameof so that code refactoring does not break storage
      public const string IsStranded = "IsStranded"; //Not nameof so that code refactoring does not break storage
      public const string RetryCount = "RetryCount"; //Not nameof so that code refactoring does not break storage
      public const string LastAttemptTime = "LastAttemptTime"; //Not nameof so that code refactoring does not break storage
      public const string FailureReason = "FailureReason"; //Not nameof so that code refactoring does not break storage
   }

   ///<summary>The outbox's per-receiver delivery stream counters: one row per receiver peer, holding the last sequence number<br/>
   /// assigned in that pair's delivery stream. A round of the outbox's numbering advances it as it gives committed dispatching rows<br/>
   /// their <see cref="OutboxTessageDispatchingTableSchemaStrings.DeliveryStreamSequenceNumber"/> (<see cref="IOutboxSqlLayer.NumberAsync"/>).</summary>
   public static class OutboxDeliveryStreamCountersSchemaStrings
   {
      public const string EndpointId = "EndpointId"; //Not nameof so that code refactoring does not break storage
      public const string LastAssignedSequenceNumber = "LastAssignedSequenceNumber"; //Not nameof so that code refactoring does not break storage
   }

   public static class PeersDatabaseSchemaStrings
   {
      public const string EndpointId = "EndpointId"; //Not nameof so that code refactoring does not break storage
   }

   public static class PeerHandledTessageTypesDatabaseSchemaStrings
   {
      public const string EndpointId = "EndpointId"; //Not nameof so that code refactoring does not break storage
      public const string HandledTessageType = "HandledTessageType"; //Not nameof so that code refactoring does not break storage
   }
}
