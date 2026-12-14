using System.Transactions;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>The exactly-once tessages one unit of work publishes or sends through the outbox, in that order. The outbox writes their<br/>
   /// rows just before the unit of work commits, and enqueues them for delivery once it has committed: asynchronously, as<br/>
   /// <see cref="AsyncWorkBeforeCommit"/>, when an asynchronous unit of work commits, and otherwise as the unit of work prepares to commit.</summary>
   ///<remarks>Each row's sequence number in its receiver's delivery stream comes from that stream's counter row, whose lock the writing<br/>
   /// transaction holds until it commits: that is what makes the stream's order the order its senders committed in. Written as the<br/>
   /// unit of work prepares, the lock is held for its commit alone. Written as the tessage was published, it was held for the rest of<br/>
   /// the unit of work, so that a unit of work that published and then went on working held up every other that published to the same<br/>
   /// receiver, whatever the order its receiver handled them in.<br/>
   /// It writes as it prepares, so it prepares with the participants that write as they prepare, such as a taggregate store: before the<br/>
   /// participants that take places in queues in commit order, and before the database commits.<br/>
   /// An asynchronous unit of work, which <see cref="TransactionScopeCe.ExecuteAsync(Func{Task},TransactionScopeOption)"/> commits, writes<br/>
   /// them asynchronously first, just before it commits, so its caller's thread isn't held through the writes: callers awaiting several<br/>
   /// units of work together have them run together. The lock is then taken there, and held through the commit as well.</remarks>
   sealed class SavesOfAUnitOfWork : VolatileTransactionParticipant
   {
      readonly Outbox _outbox;
      readonly string _unitOfWork;
      readonly List<Save> _saves = [];
      bool _hasWrittenThem;
      ///<summary>What the unit of work numbered itself, when it found no one else numbering: null when it didn't.</summary>
      IReadOnlyList<(EndpointId ReceiverId, Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.UndeliveredTessage Tessage)>? _numberedInIt;

      internal SavesOfAUnitOfWork(Outbox outbox, string unitOfWork) : base(EnlistmentOptions.EnlistDuringPrepareRequired)
      {
         _outbox = outbox;
         _unitOfWork = unitOfWork;
      }

      ///<summary>Enlists in the ambient transaction, the unit of work's: called by whoever created it, once, as the unit of work<br/>
      /// publishes or sends the first of what it saves.</summary>
      internal void EnlistInTheUnitOfWork()
      {
         var unitOfWork = Transaction.Current._assert().NotNull();
         EnsureEnlistedInAnyAmbientTransaction();
         AsyncWorkBeforeCommit.Register(unitOfWork, WriteThemAsync);
         unitOfWork.TransactionCompleted += (_, completion) =>
         {
            if(completion.Transaction._assert().NotNull().TransactionInformation.Status == TransactionStatus.Committed) Committed();
            else Leave();
         };
      }

      ///<summary>Adds <paramref name="save"/>, published or sent in the unit of work after those before it.</summary>
      internal void Add(Save save) => _outbox._uncommittedUnitsOfWork.Locked(_ =>
      {
         State.Assert(!_hasWrittenThem, $"Tessage {save.Tessage.TessageId} was published or sent in a unit of work that was about to commit: the rows of what it publishes and sends were written, so this one would have none. Publish and send before the unit of work commits.");
         _saves.Add(save);
      });

      ///<summary>Writes the rows asynchronously, just before an asynchronous unit of work commits.</summary>
      async Task WriteThemAsync()
      {
         var saves = TheSavesToWrite();
         if(saves.Count == 0) return;
         //wip: the counter-lock study's prototype: a unit of work numbers its rows itself when no one else is numbering, so that a tessage
         //   alone waits for no round of the outbox's numbering. It takes the numbering's lock only if it is free, and holds it through
         //   its commit: no unit of work waits for it, as one that finds it taken leaves its rows to the next round. The third prototype
         //   writes the rows and numbers them in one command, so that it costs no round trip more.
         _numberedInIt = await _outbox._storage.SaveAndTryToNumberAsync([..saves.Select(it => (it.Tessage, it.TheReceivers))], Numbering.MostInARound).caf();
      }

      ///<summary>Writes the rows as the unit of work prepares to commit, unless they were written before.</summary>
      protected override void OnPrepare()
      {
         var saves = TheSavesToWrite();
         //todo: Each save locks its receivers' counter rows in the order of their ids, but the saves of a unit of work lock them in the order
         //   the tessages were published: a unit of work that publishes to B and then to A can deadlock with one that publishes to A and then
         //   to B, and one of them rolls back as the deadlock's victim. Advancing each receiver's counter once for the unit of work, in the
         //   order of the receivers' ids, would lock them in one order across every unit of work.
         foreach(var save in saves) save.Write(_outbox._storage);
      }

      ///<summary>The saves to write now, all or none: none when they were written before. From now on, nothing can be published or sent.</summary>
      IReadOnlyList<Save> TheSavesToWrite() => _outbox._uncommittedUnitsOfWork.Locked(_ =>
      {
         if(_hasWrittenThem) return (IReadOnlyList<Save>)[];
         _hasWrittenThem = true;
         return _saves.ToList();
      });

      protected override void OnCommit() {}
      protected override void OnRollback() {}

      void Committed()
      {
         try
         {
            //wip: the counter-lock study's prototype: the rows have no sequence numbers, which the outbox's numbering gives them.
            if(_numberedInIt != null) _outbox._numbering.HandOver(_numberedInIt);
            if(_saves.Any(it => it.HasReceivers) && (_numberedInIt == null || _numberedInIt.Count >= Numbering.MostInARound)) _outbox._numbering.NoteACommit();
         }
         finally { Leave(); }
      }

      void Leave() => _outbox._uncommittedUnitsOfWork.Locked(it => it.Remove(_unitOfWork));
   }

   ///<summary>One exactly-once tessage a unit of work publishes or sends: as the wire carries it, and the receivers it is saved for.</summary>
   abstract class Save(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receivers)
   {
      internal TransportTessage.OutGoing Tessage { get; } = tessage;
      protected IReadOnlyList<EndpointId> Receivers { get; } = receivers;

      internal bool HasReceivers => Receivers.Count > 0;
      internal IReadOnlyList<EndpointId> TheReceivers => Receivers;

      ///<summary>The sequence number each receiver's delivery stream assigned the tessage: known once its rows are written.</summary>
      protected IReadOnlyDictionary<EndpointId, long> SequenceNumbers { get; private set; } = new Dictionary<EndpointId, long>();

      ///<summary>Writes the tessage's rows, in the unit of work's transaction as it prepares to commit.</summary>
      internal void Write(ITessageStorage storage) => SequenceNumbers = storage.SaveTessage(Tessage, Receivers);

      ///<summary>Writes the tessage's rows, in the unit of work's transaction, asynchronously, just before it commits.</summary>
      internal async Task WriteAsync(ITessageStorage storage) => SequenceNumbers = await storage.SaveTessageAsync(Tessage, Receivers).caf();

      ///<summary>Enqueues the tessage on the live connection of each receiver it was saved for, at the sequence number that receiver's<br/>
      /// stream assigned it, once its unit of work has committed.</summary>
      ///<remarks>A connection registers its routes before it starts delivering, and its stream reads the backlog before it sends its first<br/>
      /// head. A commit that missed the route is in that read; one that sees it enqueues now. If both offer the row, the stream collapses<br/>
      /// them by sequence number. A commit after the endpoint's stop has stopped the router finds no connection: the row waits for the<br/>
      /// next start.</remarks>
      internal abstract void EnqueueForDelivery(ITessagingRouter router);

      protected void EnqueueOn(ITessagingInboxConnection connection)
      {
         var receiver = connection.EndpointInformation.Id;
         this.Log().Debug($"Delivering tessage {Tessage.TessageId} to endpoint {receiver}, its unit of work having committed");
         //wip: the counter-lock study's prototype: the tessage goes with no sequence number, which the receiver's stream gives it.
         connection.EnqueueForExactlyOnceDelivery(Tessage);
      }
   }

   ///<summary>An exactly-once tevent a unit of work publishes, saved for its remembered subscribers.</summary>
   ///<remarks>The subscribers are the peer registry's remembered subscribers, never the live connections: a subscribing peer that is<br/>
   /// down when the tevent is published still gets its row, and the recovery backlog its next connection loads delivers the tevent on<br/>
   /// its return. A peer is another endpoint, so the registry never lists this one: the tevents it handles itself are dispatched to its<br/>
   /// participation handlers in-process.</remarks>
   sealed class SaveOfATevent(IPublisherTevent<IExactlyOnceTevent> wrappedTevent, TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> subscribers) : Save(tessage, subscribers)
   {
      readonly IPublisherTevent<IExactlyOnceTevent> _wrappedTevent = wrappedTevent;

      internal override void EnqueueForDelivery(ITessagingRouter router) =>
         router.SubscriberConnectionsForACommittedTevent(_wrappedTevent)
               .Where(connection => Receivers.Contains(connection.EndpointInformation.Id))
               .ForEach(EnqueueOn);
   }

   ///<summary>An exactly-once tommand a unit of work sends, saved for the one receiver it was bound to as it was sent.</summary>
   sealed class SaveOfATommand(IAtLeastOnceTommand tommand, TransportTessage.OutGoing tessage, EndpointId receiver) : Save(tessage, [receiver])
   {
      readonly Type _tommandType = tommand.GetType();
      readonly EndpointId _receiver = receiver;

      ///<remarks>Enqueued only while the receiver it was bound to is still the live handler of its type: otherwise the row waits for that<br/>
      /// receiver's next connection.</remarks>
      internal override void EnqueueForDelivery(ITessagingRouter router)
      {
         if(router.LiveConnectionToHandlerForACommittedTommand(_tommandType) is {} liveConnection && liveConnection.EndpointInformation.Id.Equals(_receiver))
            EnqueueOn(liveConnection);
      }
   }
}
