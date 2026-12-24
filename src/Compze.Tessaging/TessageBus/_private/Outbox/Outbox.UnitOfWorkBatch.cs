using System.Transactions;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>Buffers one unit of work's outgoing tessages in publication and send order. Writes their rows just before<br/>
   /// commit, asynchronously through <see cref="AsyncWorkBeforeCommit"/> or synchronously during prepare. After commit,<br/>
   /// <see cref="Numbering"/> assigns sequence numbers in each receiver's stream.</summary>
   ///<remarks>Writing last places the rows after every commit the unit of work could have read. Concurrent publishers to<br/>
   /// the same receiver can commit independently. Writes complete before participants enqueue work in commit order<br/>
   /// and before the database commits. <see cref="TransactionScopeBX.ExecuteAsync(Func{Task},TransactionScopeOption)"/><br/>
   /// runs the writes before prepare without blocking the caller's thread.</remarks>
   sealed class UnitOfWorkBatch : VolatileTransactionParticipant
   {
      readonly Outbox _outbox;
      readonly string _transactionId;
      readonly List<PendingWrite> _pendingWrites = [];
      bool _hasStartedWriting;

      internal UnitOfWorkBatch(Outbox outbox, string transactionId) : base(EnlistmentOptions.EnlistDuringPrepareRequired)
      {
         _outbox = outbox;
         _transactionId = transactionId;
      }

      ///<summary>Enlists once, when the unit of work first publishes or sends a tessage.</summary>
      internal void EnlistInUnitOfWork()
      {
         var unitOfWork = Transaction.Current._assert().NotNull();
         EnsureEnlistedInAnyAmbientTransaction();
         AsyncWorkBeforeCommit.Register(unitOfWork, WriteRowsAsync);
         unitOfWork.TransactionCompleted += (_, completion) =>
         {
            if(completion.Transaction._assert().NotNull().TransactionInformation.Status == TransactionStatus.Committed) OnTransactionCommitted();
            else RemoveBatch();
         };
      }

      ///<summary>Appends <paramref name="write"/> in publication and send order.</summary>
      internal void Add(PendingWrite write) => _outbox._batchesByTransactionId.Locked(_ =>
      {
         State.Assert(!_hasStartedWriting, $"Tessage {write.Tessage.TessageId} was published or sent in a unit of work that was about to commit: the rows of what it publishes and sends were written, so this one would have none. Publish and send before the unit of work commits.");
         _pendingWrites.Add(write);
      });

      ///<summary>Writes the rows asynchronously, just before an asynchronous unit of work commits.</summary>
      async Task WriteRowsAsync()
      {
         foreach(var write in GetPendingWrites()) await write.WriteAsync(_outbox._storage).caf();
      }

      ///<summary>Writes the rows as the unit of work prepares to commit, unless they were written before.</summary>
      protected override void OnPrepare()
      {
         foreach(var write in GetPendingWrites()) write.Write(_outbox._storage);
      }

      ///<summary>Closes the batch to further additions and returns writes with at least one receiver.<br/>
      /// Subsequent calls return an empty list.</summary>
      IReadOnlyList<PendingWrite> GetPendingWrites() => _outbox._batchesByTransactionId.Locked(_ =>
      {
         if(_hasStartedWriting) return (IReadOnlyList<PendingWrite>)[];
         _hasStartedWriting = true;
         return _pendingWrites.Where(it => it.HasReceivers).ToList();
      });

      protected override void OnCommit() {}
      protected override void OnRollback() {}

      void OnTransactionCommitted()
      {
         try
         {
            if(_pendingWrites.Any(it => it.HasReceivers)) _outbox._numbering.OnCommitted();
            foreach(var heldForPeer in _pendingWrites.SelectMany(it => it.HeldForPeerIds).GroupBy(it => it)) _outbox._heldTeventLog.ReportHeld(heldForPeer.Key, heldForPeer.Count());
         }
         finally { RemoveBatch(); }
      }

      void RemoveBatch() => _outbox._batchesByTransactionId.Locked(it => it.Remove(_transactionId));
   }

   ///<summary>A serialized tessage and its receivers at send or publication time. A tommand has one bound receiver.<br/>
   /// A tevent goes to all known subscribers, including disconnected peers that receive it on reconnection, and is held for the<br/>
   /// required peers that may subscribe to it once they have advertised.</summary>
   ///<remarks>The registry lists only other endpoints. Local participation handlers run in process.</remarks>
   sealed class PendingWrite
   {
      readonly IReadOnlyList<EndpointId> _receivers;

      readonly ITessagingSqlLayer.HeldDeliveries? _heldFor;

      internal PendingWrite(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receivers, ITessagingSqlLayer.HeldDeliveries? heldFor = null)
      {
         Tessage = tessage;
         _receivers = receivers;
         _heldFor = heldFor;
      }

      internal TransportTessage.Outgoing Tessage { get; }

      internal bool HasReceivers => _receivers.Count > 0 || _heldFor != null;

      internal IReadOnlyList<EndpointId> HeldForPeerIds => _heldFor?.PeerIds ?? [];

      ///<summary>Writes the tessage's rows, in the unit of work's transaction as it prepares to commit.</summary>
      internal void Write(ITessageStorage storage) => storage.SaveTessage(Tessage, _receivers, _heldFor);

      ///<summary>Writes the tessage's rows, in the unit of work's transaction, asynchronously, just before it commits.</summary>
      internal async Task WriteAsync(ITessageStorage storage) => await storage.SaveTessageAsync(Tessage, _receivers, _heldFor).caf();
   }
}
