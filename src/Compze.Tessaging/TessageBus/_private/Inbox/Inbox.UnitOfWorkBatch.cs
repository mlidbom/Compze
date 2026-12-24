using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Batches self-sent tommands in send order. Just before commit, the inbox writes their rows and reserves<br/>
   /// ready queue positions. The transaction holds the self-send stream's admission row lock from sequence<br/>
   /// number assignment through commit, so queue order matches commit order.<br/>
   /// Deferring writes until prepare avoids blocking concurrent self-sends during the sender's other work.<br/>
   /// Asynchronous units of work use <see cref="AsyncWorkBeforeCommit"/> to write without blocking the caller's thread.</summary>
   sealed class UnitOfWorkBatch : VolatileTransactionParticipant
   {
      readonly Inbox _inbox;
      readonly string _transactionId;
      readonly List<(HandlerExecutionEngine.Coordinator.SelfSendAdmission Admission, TransportTessage.Incoming Tessage)> _admissions = [];
      bool _hasStartedWriting;

      internal UnitOfWorkBatch(Inbox inbox, string transactionId) : base(EnlistmentOptions.EnlistDuringPrepareRequired)
      {
         _inbox = inbox;
         _transactionId = transactionId;
      }

      ///<summary>Enlists on the first self-send in the ambient unit of work.</summary>
      internal void EnlistInUnitOfWork()
      {
         var unitOfWork = Transaction.Current._assert().NotNull();
         EnsureEnlistedInAnyAmbientTransaction();
         AsyncWorkBeforeCommit.Register(unitOfWork, WriteRowsAsync);
         unitOfWork.TransactionCompleted += (_, _) => _inbox._batchesByTransactionId.Locked(it => it.Remove(_transactionId));
      }

      ///<summary>Appends <paramref name="tessage"/> and its pending <paramref name="admission"/> in send order.</summary>
      internal void Add(HandlerExecutionEngine.Coordinator.SelfSendAdmission admission, TransportTessage.Incoming tessage) => _inbox._batchesByTransactionId.Locked(_ =>
      {
         State.Assert(!_hasStartedWriting, $"Tommand {tessage.TessageId} was sent to the endpoint itself in a unit of work that was about to commit: the rows of what it sends the endpoint were written, so this one would have none. Send before the unit of work commits.");
         _admissions.Add((admission, tessage));
      });

      ///<summary>Writes the rows and reserves ready queue positions asynchronously before commit.</summary>
      async Task WriteRowsAsync()
      {
         foreach(var (admission, tessage) in GetPendingAdmissions())
         {
            await _inbox._storage.SaveSelfSentTessageAsync(tessage).caf();
            admission.EnqueuePendingSenderCommit(tessage);
         }
      }

      ///<summary>Writes the rows and reserves ready queue positions during prepare unless already written.</summary>
      protected override void OnPrepare()
      {
         foreach(var (admission, tessage) in GetPendingAdmissions())
         {
            _inbox._storage.SaveSelfSentTessage(tessage);
            admission.EnqueuePendingSenderCommit(tessage);
         }
      }

      ///<summary>Closes the batch and returns its pending admissions. Later calls return an empty list.</summary>
      IReadOnlyList<(HandlerExecutionEngine.Coordinator.SelfSendAdmission Admission, TransportTessage.Incoming Tessage)> GetPendingAdmissions() =>
         _inbox._batchesByTransactionId.Locked(_ =>
         {
            if(_hasStartedWriting) return (IReadOnlyList<(HandlerExecutionEngine.Coordinator.SelfSendAdmission, TransportTessage.Incoming)>)[];
            _hasStartedWriting = true;
            return _admissions.ToList();
         });

      protected override void OnCommit() {}
      protected override void OnRollback() {}
   }
}
