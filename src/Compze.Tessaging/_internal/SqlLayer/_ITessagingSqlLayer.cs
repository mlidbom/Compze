using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;

using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.GoneTypes;
using Compze.Internals.Contracts;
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
      ///<summary>Persists the tessage with one dispatching row per receiver, bound at save: a tevent's known subscribers,<br/>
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
      ///<remarks>Only rows that have a sequence number are marked, so a mark never locks a row that a numbering round is numbering.</remarks>
      Task<int> MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId endpointId);

      ///<summary>Returns up to <paramref name="maxCount"/> received, unstranded tessage IDs for outbox cleanup without taking a lock.<br/>
      /// Only rows below the stream floor qualify. The floor is the last received sequence number before the first unreceived<br/>
      /// row that isn't stranded, or the last received one of all if there is no such row. So every delivery still to be made<br/>
      /// has its predecessor at or above the floor. A stranded row is never delivered, and never a predecessor while unreceived<br/>
      /// (<see cref="GetDeliveryStreamPredecessorSequenceNumberAsync"/>), so rows above one are deleted as any other.<br/>
      /// A replay of an already received tessage is identified by its admission high-water mark alone, even if its<br/>
      /// declared predecessor changes. Receipt is irreversible, so selected rows remain eligible until deletion.</summary>
      Task<IReadOnlyList<TessageId>> GetDeletableReceivedTessageIdsAsync(EndpointId receiverId, int maxCount, CancellationToken cancellationToken);

      ///<summary>Deletes received, unstranded dispatching rows for <paramref name="receiverId"/> in the caller's transaction.<br/>
      /// Locks each tessage row first so concurrent cleanup for different receivers serializes on that row.<br/>
      /// The last receiver to delete a dispatching row also deletes the tessage.</summary>
      Task DeleteReceivedTessagesAsync(EndpointId receiverId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/> as<br/>
      /// received, as the receiver said it is: the receiver admitted it before this endpoint recorded its delivery, and the stranding<br/>
      /// followed. Returns whether a stranded tessage there is recorded as received now, by this call or an earlier one: false when the<br/>
      /// outbox has no tessage there. Throws when it has one that isn't stranded.</summary>
      Task<bool> TryMarkStrandedTessageAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId endpointId, string failureReason, DateTime lastAttemptUtc, CancellationToken cancellationToken);

      ///<summary>Every tessage bound to <paramref name="endpointId"/> and not yet received: those the outbox's numbering has numbered,<br/>
      /// the endpoint's recovery backlog, in the pair's delivery stream sequence order, so that recovery re-establishes in-order<br/>
      /// delivery; and those it has yet to number, with no sequence number. Stranded tessages are excluded — a stranded tommand<br/>
      /// waits for explicit resolution (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>), never for delivery. So are the tevents held<br/>
      /// for the endpoint (<see cref="GetHeldTeventsAsync"/>), which aren't bound to it.</summary>
      Task<IReadOnlyList<UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>How many undelivered tessages of each type that is gone from this deployment there are for each receiver, stranded ones not counted,<br/>
      /// and the SQL that deletes them. None of them can be sent: loading the receiver's backlog fails on the first.</summary>
      Task<UndeliveredTessagesOfGoneTypes> GetUndeliveredTessagesOfGoneTypesAsync(CancellationToken cancellationToken);

      ///<summary>Stores <paramref name="typeClosure"/>, for the tevents held with it to refer to, unless it is stored already: one<br/>
      /// statement, in the ambient transaction if there is one.</summary>
      void StoreTypeClosure(TeventTypeClosure typeClosure);

      ///<summary>The type ids of the stored <see cref="TeventTypeClosure"/> with <paramref name="typeClosureId"/>: none if it isn't stored.</summary>
      Task<IReadOnlyList<string>> GetTypeClosureTypeIdsAsync(Guid typeClosureId, CancellationToken cancellationToken);

      ///<summary>How many tevents are held for each peer that any are held for.</summary>
      Task<IReadOnlyList<(EndpointId PeerId, long Count)>> CountHeldTeventsAsync(CancellationToken cancellationToken);

      ///<summary>At most <paramref name="maxCount"/> of the tevents held for <paramref name="peerId"/>, in no particular order.</summary>
      ///<remarks>Returns every tevent whose mark was committed before the call, unless there are more than <paramref name="maxCount"/>. One<br/>
      /// that commits meanwhile may be left out.</remarks>
      Task<IReadOnlyList<HeldTevent>> GetHeldTeventsAsync(EndpointId peerId, int maxCount, CancellationToken cancellationToken);

      ///<summary>Those of the tevents <paramref name="tessageIds"/> that are held for <paramref name="peerId"/>.</summary>
      Task<IReadOnlyList<HeldTevent>> GetHeldTeventsAmongAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Deletes the marks that hold <paramref name="tessageIds"/> for <paramref name="peerId"/>: their dispatching rows are then<br/>
      /// like any other. Runs in the caller's ambient transaction.</summary>
      Task DeleteHeldTeventMarksAsync(EndpointId peerId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Deletes the undelivered dispatching rows of <paramref name="tessageIds"/> to <paramref name="receiverId"/>, and each tessage that no<br/>
      /// other receiver's row refers to, in the caller's ambient transaction. Locks the tessage rows first, as<br/>
      /// <see cref="DeleteReceivedTessagesAsync"/> does.</summary>
      Task DeleteUndeliveredTessagesAsync(EndpointId receiverId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded, stored and visible, but<br/>
      /// excluded from the recovery backlog — the fate of every undelivered tessage whose bound receiver's shrunk advertisement<br/>
      /// no longer serves its type. A stranded tessage awaits explicit resolution<br/>
      /// (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>). Runs in the caller's ambient transaction.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Locks the counter row of the stream to <paramref name="receiverId"/>, creating it if it has none, to the end of the<br/>
      /// caller's transaction, and returns the last sequence number it assigned. A round of the outbox's numbering locks the counters<br/>
      /// it advances; saves never do.</summary>
      Task<long> LockDeliveryStreamCounterAsync(EndpointId receiverId, CancellationToken cancellationToken);

      ///<summary>The highest write order, the tessage row's generated id, among the committed, unstranded dispatching rows that have no<br/>
      /// sequence number, whatever their receiver: 0 when there are none. A round reads it in a statement of its own, before it reads<br/>
      /// the rows up to it, so that a unit of work that committed before another wrote its rows is numbered no later than that one:<br/>
      /// it had committed before the bound's row was written, so the read of the rows sees it.</summary>
      Task<long> GetUnnumberedUpperBoundAsync(CancellationToken cancellationToken);

      ///<summary>The committed, unstranded dispatching rows that have no sequence number, and whose write order is at most<br/>
      /// <paramref name="bound"/>, in write order, and a tessage's rows in the order of their receivers' ids, at most <paramref name="maxCount"/>.<br/>
      /// Unless that cuts it off, a tessage's rows are all there or none are, also when it commits meanwhile.</summary>
      Task<IReadOnlyList<UnnumberedTessage>> GetUnnumberedTessagesUpToAsync(long bound, int maxCount, CancellationToken cancellationToken);

      ///<summary>Gives each of <paramref name="numbers"/>' tessages its sequence number in the stream to <paramref name="receiverId"/>, and<br/>
      /// sets the counter row's last assigned sequence number to <paramref name="lastAssigned"/>.</summary>
      Task NumberAsync(EndpointId receiverId, IReadOnlyList<(TessageId TessageId, long SequenceNumber)> numbers, long lastAssigned, CancellationToken cancellationToken);

      Task InitAsync();
   }

   ///<summary>Stores admitted tessages until the handling transaction deletes them (<see cref="DeleteHandledAsync"/>).<br/>
   /// Failed tessages remain available for administrative retry. Admission identifies replays by the sender's<br/>
   /// high-water mark (<see cref="InboxDeliveryStreamAdmissionsSchemaStrings"/>).</summary>
   public interface IInboxSqlLayer : ITommandExecutionSqlLayer
   {
      ///<summary>In one command, lock the sender's high-water mark, admit the new suffix of <paramref name="batch"/> and<br/>
      /// advance to its last position. First contact starts at zero. A replay or a rejection leaves the mark unchanged.<br/>
      /// Insert in stream order so recovery by generated id preserves that order. Check the result with<br/>
      /// <see cref="InboxBatch.VerifyAdmission"/> before committing.</summary>
      Task<InboxBatch.Admission> AdmitAsync(InboxBatch batch);

      ///<summary>Opens the endpoint's stream to itself, unless it is open already: the endpoint's own row of the admissions table<br/>
      /// (<see cref="InboxDeliveryStreamAdmissionsSchemaStrings"/>), with nothing admitted yet. Run at the inbox's start, while<br/>
      /// the endpoint's process lock is held, so that no two sends to the endpoint itself race to create the row.</summary>
      Task OpenSelfSendStreamAsync(EndpointId endpointId);

      ///<summary>Admits a tessage the endpoint <paramref name="endpointId"/> sends itself, in the sender's ambient transaction, by<br/>
      /// synchronous commands on the calling thread, each one statement: advances the endpoint's stream to itself<br/>
      /// (<see cref="OpenSelfSendStreamAsync"/>) by one and registers the tessage at that sequence number, awaiting handling, in the<br/>
      /// same act. The advance takes the row lock of the stream's admission row, held to the end of the sender's transaction, so the<br/>
      /// transactions that send to the endpoint itself commit one after another: sequence order, and the order of the inbox table's<br/>
      /// <see cref="InboxTessageDatabaseSchemaStrings.GeneratedId"/> that the recovery scan reads, are commit order. Called as the sender's<br/>
      /// transaction prepares to commit, so that the lock is held for its commit alone.</summary>
      void SaveSelfSentTessage(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId);

      ///<summary>The asynchronous form of <see cref="SaveSelfSentTessage"/>: the same advance and the same row, in the sender's<br/>
      /// transaction, called just before an asynchronous sender commits, so that the lock is held for its commit alone.</summary>
      Task SaveSelfSentTessageAsync(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Claims the tessage's row for the caller's handling execution, exclusively: rides the caller's ambient<br/>
      /// handling transaction, taking a row-level claim held to its end, so the claim and the handler's work commit or roll<br/>
      /// back as one. Waits for any writer before checking <see cref="InboxTessageDatabaseSchemaStrings.Status"/>.
      /// Returns false once handling has finished: the row is gone, or marked failed. A locked row whose writer rolls back remains<br/>
      /// available to claim.</summary>
      Task<bool> TryClaimForHandlingAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>Returns admitted but unhandled tessages in admission order for recovery. The generated ID preserves stream<br/>
      /// order because admission is serialized per sender. The sender may already have received an acknowledgement.<br/>
      /// Waits for writers before reading status and failed handling attempts because a previous process might<br/>
      /// have lost the reply to its commit.</summary>
      Task<IReadOnlyList<UnhandledTessage>> GetUnhandledTessagesAsync(CancellationToken cancellationToken);

      ///<summary>Deletes the row in the handling transaction. Returns zero if it is no longer unhandled.<br/>
      /// The high-water mark identifies redeliveries after deletion.</summary>
      Task<int> DeleteHandledAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>Records a failed handling attempt, its exception and <paramref name="failingDuration"/> in a separate transaction<br/>
      /// for recovery. Returns zero if handling already committed and its acknowledgement was lost.</summary>
      Task<int> RecordFailedHandlingAttemptAsync(TessageId tessageId, string exceptionStackTrace, string exceptionMessage, string exceptionType, TimeSpan failingDuration, CancellationToken cancellationToken);

      ///<summary>Marks the tessage failed: its retry policy gave up on it, and it isn't handled again until it is retried<br/>
      /// (<see cref="TryMarkForRetryAsync"/>). Records <paramref name="markedFailedUtc"/>, when it was marked, for administration<br/>
      /// to show.</summary>
      Task<int> MarkAsFailedAsync(TessageId tessageId, TypeId storedType, TypeId? wrappedTeventType, DateTime markedFailedUtc, CancellationToken cancellationToken);

      ///<summary>The failed rows selected by <paramref name="query"/>, oldest mark first and ties in admission order.</summary>
      Task<IReadOnlyList<FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken);

      ///<summary>Resets the failure timestamp and failing duration for administrative retry. Preserves the failed handling<br/>
      /// attempt count and the last exception. Only the call that updates the row receives the tessage for enqueueing.</summary>
      Task<UnhandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken);

      Task InitAsync(bool includeUnhandledTypes = true);
   }

   ///<summary>The peer registry's persistence: the endpoint's durable memory of its peers and their last-known advertisements<br/>
   /// (see <see cref="IPeerRegistry"/> and <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
   public interface IPeerRegistrySqlLayer
   {
      ///<summary>Replaces <paramref name="peerId"/>'s stored advertisement wholesale — creating the peer on first contact.<br/>
      /// The caller runs it inside its own transaction, so a reader never sees a half-replaced advertisement.</summary>
      Task SaveAdvertisementAsync(EndpointId peerId, IReadOnlySet<string> handledTessageTypes, CancellationToken cancellationToken);

      ///<summary>Every known peer, with its stored advertisement.</summary>
      Task<IReadOnlyList<PersistedPeer>> GetPeersAsync(CancellationToken cancellationToken);

      Task InitAsync();
   }

   ///<summary>One known peer as persisted: its identity and its last-known advertisement.</summary>
   public class PersistedPeer(EndpointId id, IReadOnlySet<string> handledTessageTypes)
   {
      public EndpointId Id { get; } = id;

      //todo: We seem to always serialize and persist TypeIds as nothing more than strings. We should have a value type for this.
      ///<summary>The canonical type-id strings of the remotable tessage types the peer advertised — the same strings its<br/>
      /// <see cref="EndpointInformation.HandledTessageTypes"/> carries on the wire.</summary>
      public IReadOnlySet<string> HandledTessageTypes { get; } = handledTessageTypes;
   }

   ///<param name="serializedTessage">The tessage's body.</param>
   ///<param name="typeId">The type it is stored as.</param>
   ///<param name="tessageId">Its identity.</param>
   ///<param name="receiverEndpointIds">The bound receivers.</param>
   ///<param name="heldFor">The peers it is held for, beside those receivers. Null if there are none.</param>
   public class OutboxTessageWithReceivers(string serializedTessage, TypeId typeId, TessageId tessageId, IEnumerable<EndpointId> receiverEndpointIds, HeldDeliveries? heldFor = null)
   {
      internal string SerializedTessage { get; } = serializedTessage;
      internal TypeId TypeId { get; } = typeId;
      internal TessageId TessageId { get; } = tessageId;

      ///<summary>Every endpoint with a dispatching row: the bound receivers, and the peers the tessage is held for.</summary>
      internal IReadOnlyList<EndpointId> ReceiverEndpointIds { get; } = [.. receiverEndpointIds, ..heldFor?.PeerIds ?? []];

      ///<summary>The peers with a mark that holds the tessage for them.</summary>
      internal HeldDeliveries? HeldFor { get; } = heldFor;
   }

   ///<summary>The required peers that a tevent is stored for before their first advertisement since the endpoint started, which decides<br/>
   /// whether they get it: see <c>src/Compze.Tessaging/dev_docs/holding-exactly-once-tevents-for-required-peers.md</c>.</summary>
   public class HeldDeliveries
   {
      internal HeldDeliveries(IReadOnlyList<EndpointId> peerIds, TeventTypeClosure typeClosure)
      {
         Argument.Assert(peerIds.Count > 0);
         PeerIds = peerIds;
         TypeClosure = typeClosure;
      }

      internal IReadOnlyList<EndpointId> PeerIds { get; }

      ///<summary>What could match the tevent's type when it was published.</summary>
      internal TeventTypeClosure TypeClosure { get; }
   }

   ///<summary>One tevent held for a peer: its type now, and the <see cref="TeventTypeClosure"/> it was published with.</summary>
   public class HeldTevent(TessageId tessageId, TypeId typeId, Guid typeClosureId)
   {
      internal TessageId TessageId { get; } = tessageId;
      internal TypeId TypeId { get; } = typeId;
      internal Guid TypeClosureId { get; } = typeClosureId;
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
   /// start (see <see cref="IInboxSqlLayer.GetUnhandledTessagesAsync"/>), or made unhandled again by a retry (see<br/>
   /// <see cref="IInboxSqlLayer.TryMarkForRetryAsync"/>): exactly what enqueueing for handling needs — identity, sender, type<br/>
   /// for deserialization, the serialized body, and how its handling has failed so far.</summary>
   public class UnhandledTessage(TessageId tessageId, EndpointId senderEndpointId, InboxTessageTypes.TessageType type, string serializedTessage, int failedHandlingAttempts, TimeSpan failingDuration)
   {
      internal TessageId TessageId { get; } = tessageId;

      ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
      internal EndpointId SenderEndpointId { get; } = senderEndpointId;

      ///<summary>Gone only until the endpoint's start has checked it, which then fails (<see cref="GoneTypesGuard"/>).</summary>
      internal InboxTessageTypes.TessageType Type { get; } = type;
      internal string SerializedTessage { get; } = serializedTessage;

      ///<summary>Failed handling attempts recorded across processes and administrative retries<br/>
      /// (<see cref="InboxTessageDatabaseSchemaStrings.ExceptionCount"/>).</summary>
      internal int FailedHandlingAttempts { get; } = failedHandlingAttempts;

      ///<summary>Failing duration at the last recorded failure. Zero for new tessages and after administrative retry.</summary>
      internal TimeSpan FailingDuration { get; } = failingDuration;
   }

   ///<summary>One tessage the inbox marked failed, as administration lists it (see<br/>
   /// <see cref="IInboxSqlLayer.GetFailedTessagesAsync"/>): what it is, who sent it, how its handling failed, and when it was<br/>
   /// marked.</summary>
   public class FailedTessage(long generatedId, TessageId tessageId, EndpointId senderEndpointId, InboxTessageTypes types, int storedTypeId, int? wrappedTypeId, string serializedTessage, int failedHandlingAttempts, TimeSpan failingDuration, DateTime markedFailedUtc, string exceptionType, string exceptionMessage, string exceptionStackTrace)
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

      internal InboxTessageTypes.TessageType Type => _types.GetTessageType(_storedTypeId, _wrappedTypeId);

      ///<summary>Whether the inbox can handle the tessage again. It can't while its <see cref="Type"/> is gone. A nontransactional tommand<br/>
      /// is never handled again: its terminal failure has already committed its outcome.</summary>
      internal bool CanBeRetried => !Type.IsGone && !Type.IsNonTransactionalTommand;

      ///<summary>Reads the stored body with the endpoint's serializer and the same identity check as inbox handling.<br/>
      /// Returns the validated inner tevent when the body is a publisher wrapper. Only for a <see cref="Type"/> that isn't gone.</summary>
      internal ITessage DeserializeApplicationTessage(ITypeMap typeMap, TessagingSerializer serializer)
      {
         var incoming = new TransportTessage.Incoming(SerializedTessage, Type.StoredType.CanonicalString, TessageId, typeMap, serializer);
         incoming.GetOrDeserializeTessage();
         return incoming.DeserializedApplicationTessage._assert().NotNull();
      }

      internal string SerializedTessage { get; } = serializedTessage;

      ///<summary>Failed handling attempts across all processes.</summary>
      internal int FailedHandlingAttempts { get; } = failedHandlingAttempts;

      ///<summary>How long the tessage's handling had been failing when its retry policy gave up on it.</summary>
      internal TimeSpan FailingDuration { get; } = failingDuration;

      internal DateTime MarkedFailedUtc { get; } = markedFailedUtc;

      ///<summary>Full type name of the exception from the last failed handling attempt.</summary>
      internal string ExceptionType { get; } = exceptionType;

      internal string ExceptionMessage { get; } = exceptionMessage;
      internal string ExceptionStackTrace { get; } = exceptionStackTrace;
   }

   ///<summary>The shared endpoint catalog records each endpoint's identity and creation time and enforces unique endpoint names.<br/>
   /// <see cref="TryTakeProcessLockAsync"/> allows one process to run each endpoint. Each lock uses a dedicated database<br/>
   /// session and survives process pauses. A crash releases the lock, allowing a new process to start.<br/>
   /// <see cref="FindProcessLockHolderAsync"/> identifies the holder when another process attempts to claim the endpoint.</summary>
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
      /// claim is rejected immediately: the holder holding proves it alive, so there is nothing to wait for. Disposing the<br/>
      /// returned hold releases the lock for the endpoint's next process; the holding process dying releases it too, through<br/>
      /// the infrastructure. <paramref name="onLockLost"/> reports the one way the lock can be lost without being<br/>
      /// released: the holding database session dying under a live holder — the domain database unreachable from this process.</summary>
      Task<IAsyncDisposable?> TryTakeProcessLockAsync(string lockName, string purpose, Action<Exception> onLockLost);

      ///<summary>Requests handover when another process holds the lock. A separate request lock serializes requesters and<br/>
      /// allows <see cref="FindProcessLockRequesterAsync"/> to identify the current requester. Both waits share<br/>
      /// <paramref name="timeout"/>. <paramref name="cancellationToken"/> cancels the wait.</summary>
      Task<ProcessLockHandoverResult> TryTakeProcessLockWithHandoverAsync(string lockName, string purpose, WaitTimeout timeout, Action<Exception> onLockLost, CancellationToken cancellationToken);

      ///<summary>Returns the requester, its purpose, machine and request time, or null if no process is requesting the lock.<br/>
      /// <paramref name="cancellationToken"/> cancels connection setup and the query.</summary>
      Task<string?> FindProcessLockRequesterAsync(string lockName, CancellationToken cancellationToken);

      ///<summary>Who last recorded itself as the holder of the process lock named <paramref name="lockName"/>, as it took it: what for, which<br/>
      /// process, on which machine, and since when. Read when a claim is rejected, which means the lock is held, so it names the live<br/>
      /// holder; null when that holder took the lock this instant and hasn't recorded itself yet, or when its record is gone, as with a<br/>
      /// database emptied while it held the lock.</summary>
      Task<string?> FindProcessLockHolderAsync(string lockName);

      ///<summary>Identifies the domain database and server so an operator can inspect their locks after a rejected endpoint claim.</summary>
      Task<string> GetDatabaseDescriptionAsync();

      Task InitAsync();

      //todo: Removing an endpoint's storage = dropping its prefixed table-set and deleting its catalog entry (rejected while
      //its process lock is held). Increment 7 of the administration bus - see
      //src/Compze.Tessaging/dev_docs/TODO/tessaging-administration-bus.md - and awaits its first consumer.
   }

   ///<summary>The result of <see cref="IEndpointCatalogSqlLayer.TryTakeProcessLockWithHandoverAsync"/>. A timeout can expire<br/>
   /// before this process requests handover if another process holds the request lock.</summary>
   public class ProcessLockHandoverResult(IAsyncDisposable? hold, TimeSpan? requestDuration)
   {
      ///<summary>Disposing the returned handle releases the lock. Null if the request was unsuccessful.</summary>
      internal IAsyncDisposable? Hold { get; } = hold;

      ///<summary>Time spent requesting handover before rejection. Null on success or if no request was made.</summary>
      internal TimeSpan? RequestDuration { get; } = requestDuration;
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
      public const string FailingDurationMilliseconds = "FailingTimeMilliseconds"; //Not nameof so that code refactoring does not break storage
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

   ///<summary>The marks of the outbox's held tevents: one row for each tevent and required peer it is held for, beside the ordinary<br/>
   /// dispatching row. A dispatching row without one is bound to its receiver.</summary>
   public static class OutboxHeldTeventsSchemaStrings
   {
      public const string EndpointId = "EndpointId"; //Not nameof so that code refactoring does not break storage
      public const string TessageId = "TessageId"; //Not nameof so that code refactoring does not break storage
      public const string TypeClosureId = "TypeClosureId"; //Not nameof so that code refactoring does not break storage
   }

   ///<summary>The type closures that the held tevents were published with (<see cref="TeventTypeClosure"/>): one row for each type in one.</summary>
   public static class OutboxHeldTeventTypeClosuresSchemaStrings
   {
      public const string TypeClosureId = "TypeClosureId"; //Not nameof so that code refactoring does not break storage
      public const string TypeId = "TypeId"; //Not nameof so that code refactoring does not break storage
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
