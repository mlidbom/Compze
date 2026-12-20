using System.Transactions;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>The exactly-once tessages one unit of work publishes or sends through the outbox, in that order. The outbox writes their<br/>
   /// rows just before the unit of work commits: asynchronously, as <see cref="AsyncWorkBeforeCommit"/>, when an asynchronous unit of<br/>
   /// work commits, and otherwise as the unit of work prepares to commit. Once it has committed, it has the outbox's<br/>
   /// <see cref="Numbering"/> give the rows their sequence numbers in their receivers' delivery streams.</summary>
   ///<remarks>The rows are written last, once the unit of work has done all it does, so that everything its tessages could depend on<br/>
   /// was read before: a unit of work whose rows are written after another committed comes after it in every stream. The writes take<br/>
   /// no lock that another unit of work waits for, so units of work that publish to the same receiver commit side by side.<br/>
   /// It writes as it prepares, so it prepares with the participants that write as they prepare, such as a taggregate store: before the<br/>
   /// participants that take places in queues in commit order, and before the database commits.<br/>
   /// An asynchronous unit of work, which <see cref="TransactionScopeBX.ExecuteAsync(Func{Task},TransactionScopeOption)"/> commits, writes<br/>
   /// them asynchronously first, just before it commits, so its caller's thread isn't held through the writes: callers awaiting several<br/>
   /// units of work together have them run together.</remarks>
   sealed class SavesOfAUnitOfWork : VolatileTransactionParticipant
   {
      readonly Outbox _outbox;
      readonly string _unitOfWork;
      readonly List<Save> _saves = [];
      bool _hasWrittenThem;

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
         foreach(var save in TheSavesToWrite()) await save.WriteAsync(_outbox._storage).caf();
      }

      ///<summary>Writes the rows as the unit of work prepares to commit, unless they were written before.</summary>
      protected override void OnPrepare()
      {
         foreach(var save in TheSavesToWrite()) save.Write(_outbox._storage);
      }

      ///<summary>The saves to write now, all or none: none when they were written before. A tessage bound to no receiver, such as a<br/>
      /// tevent no peer subscribes to, has nothing to deliver, so it has no rows to write. From now on, nothing can be published or sent.</summary>
      IReadOnlyList<Save> TheSavesToWrite() => _outbox._uncommittedUnitsOfWork.Locked(_ =>
      {
         if(_hasWrittenThem) return (IReadOnlyList<Save>)[];
         _hasWrittenThem = true;
         return _saves.Where(it => it.HasReceivers).ToList();
      });

      protected override void OnCommit() {}
      protected override void OnRollback() {}

      void Committed()
      {
         try
         {
            if(_saves.Any(it => it.HasReceivers)) _outbox._numbering.NoteACommit();
         }
         finally { Leave(); }
      }

      void Leave() => _outbox._uncommittedUnitsOfWork.Locked(it => it.Remove(_unitOfWork));
   }

   ///<summary>One exactly-once tessage a unit of work publishes or sends: as the wire carries it, and the receivers it is saved for: a<br/>
   /// tevent's remembered subscribers, a tommand's one receiver, bound as it was sent.</summary>
   ///<remarks>A tevent's subscribers are the peer registry's remembered subscribers, never the live connections: a subscribing peer that<br/>
   /// is down when the tevent is published still gets its row, and its stream delivers the tevent on its return. A peer is another<br/>
   /// endpoint, so the registry never lists this one: the tevents it handles itself are dispatched to its participation handlers<br/>
   /// in-process.</remarks>
   sealed class Save
   {
      readonly IReadOnlyList<EndpointId> _receivers;

      internal Save(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receivers)
      {
         Tessage = tessage;
         _receivers = receivers;
      }

      internal TransportTessage.OutGoing Tessage { get; }

      internal bool HasReceivers => _receivers.Count > 0;

      ///<summary>Writes the tessage's rows, in the unit of work's transaction as it prepares to commit.</summary>
      internal void Write(ITessageStorage storage) => storage.SaveTessage(Tessage, _receivers);

      ///<summary>Writes the tessage's rows, in the unit of work's transaction, asynchronously, just before it commits.</summary>
      internal async Task WriteAsync(ITessageStorage storage) => await storage.SaveTessageAsync(Tessage, _receivers).caf();
   }
}
