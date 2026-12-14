using System.Transactions;
using Compze.Contracts;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>The tommands one unit of work sends the endpoint itself, in the order sent, each admitted already. The inbox writes their<br/>
   /// rows, and they take their places in the line, as the unit of work prepares to commit.</summary>
   ///<remarks>Each row's sequence number in the endpoint's stream to itself comes from that stream's admission row, whose lock the<br/>
   /// writing transaction holds until it commits, and the tommand takes its place in the line while the lock is held: that is what<br/>
   /// makes the line's order of the endpoint's own tommands the order their senders committed in. Written as the unit of work<br/>
   /// prepares, the lock is held for its commit alone. Written as the tommand was sent, it was held for the rest of the unit of work,<br/>
   /// so that a unit of work that sent and then went on working held up every other that sent the endpoint a tommand.<br/>
   /// It writes as it prepares, so it prepares with the participants that write as they prepare, such as a taggregate store, before<br/>
   /// the database commits.</remarks>
   sealed class AdmissionsOfAUnitOfWork : VolatileTransactionParticipant
   {
      readonly Inbox _inbox;
      readonly string _unitOfWork;
      readonly List<(HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself Admission, TransportTessage.InComing Tessage)> _admissions = [];
      bool _hasPrepared;

      internal AdmissionsOfAUnitOfWork(Inbox inbox, string unitOfWork) : base(EnlistmentOptions.EnlistDuringPrepareRequired)
      {
         _inbox = inbox;
         _unitOfWork = unitOfWork;
      }

      ///<summary>Enlists in the ambient transaction, the unit of work's: called by whoever created it, once, as the unit of work sends<br/>
      /// the endpoint the first of its tommands.</summary>
      internal void EnlistInTheUnitOfWork()
      {
         var unitOfWork = Transaction.Current._assert().NotNull();
         EnsureEnlistedInAnyAmbientTransaction();
         unitOfWork.TransactionCompleted += (_, _) => _inbox._uncommittedUnitsOfWork.Locked(it => it.Remove(_unitOfWork));
      }

      ///<summary>Adds <paramref name="tessage"/>, admitted by <paramref name="admission"/>, sent in the unit of work after those before it.</summary>
      internal void Add(HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself admission, TransportTessage.InComing tessage) => _inbox._uncommittedUnitsOfWork.Locked(_ =>
      {
         State.Assert(!_hasPrepared, $"Tommand {tessage.TessageId} was sent to the endpoint itself in a unit of work that had prepared to commit: the rows of what it sends the endpoint were written, so this one would have none. Send before the unit of work commits.");
         _admissions.Add((admission, tessage));
      });

      protected override void OnPrepare()
      {
         var admissions = _inbox._uncommittedUnitsOfWork.Locked(_ =>
         {
            _hasPrepared = true;
            return _admissions.ToList();
         });
         foreach(var (admission, tessage) in admissions)
         {
            _inbox._storage.SaveTessageSentToItself(tessage);
            admission.TakeAPlaceInTheLine(tessage);
         }
      }

      protected override void OnCommit() {}
      protected override void OnRollback() {}
   }
}
