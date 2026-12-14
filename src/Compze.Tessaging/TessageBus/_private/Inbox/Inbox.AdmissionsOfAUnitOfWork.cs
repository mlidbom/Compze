using System.Transactions;
using Compze.Contracts;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>The tommands one unit of work sends the endpoint itself, in the order sent, each admitted already. The inbox writes their<br/>
   /// rows, and they take their places in the line, just before the unit of work commits: asynchronously, as<br/>
   /// <see cref="AsyncWorkBeforeCommit"/>, when an asynchronous unit of work commits, and otherwise as the unit of work prepares to commit.</summary>
   ///<remarks>Each row's sequence number in the endpoint's stream to itself comes from that stream's admission row, whose lock the<br/>
   /// writing transaction holds until it commits, and the tommand takes its place in the line while the lock is held: that is what<br/>
   /// makes the line's order of the endpoint's own tommands the order their senders committed in. Written as the unit of work<br/>
   /// prepares, the lock is held for its commit alone. Written as the tommand was sent, it was held for the rest of the unit of work,<br/>
   /// so that a unit of work that sent and then went on working held up every other that sent the endpoint a tommand.<br/>
   /// It writes as it prepares, so it prepares with the participants that write as they prepare, such as a taggregate store, before<br/>
   /// the database commits.<br/>
   /// An asynchronous unit of work writes them asynchronously first, just before it commits, so its caller's thread isn't held through<br/>
   /// the writes. The lock is then taken there, and held through the commit as well.</remarks>
   sealed class AdmissionsOfAUnitOfWork : VolatileTransactionParticipant
   {
      readonly Inbox _inbox;
      readonly string _unitOfWork;
      readonly List<(HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself Admission, TransportTessage.InComing Tessage)> _admissions = [];
      bool _hasWrittenThem;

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
         AsyncWorkBeforeCommit.Register(unitOfWork, WriteThemAsync);
         unitOfWork.TransactionCompleted += (_, _) => _inbox._uncommittedUnitsOfWork.Locked(it => it.Remove(_unitOfWork));
      }

      ///<summary>Adds <paramref name="tessage"/>, admitted by <paramref name="admission"/>, sent in the unit of work after those before it.</summary>
      internal void Add(HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself admission, TransportTessage.InComing tessage) => _inbox._uncommittedUnitsOfWork.Locked(_ =>
      {
         State.Assert(!_hasWrittenThem, $"Tommand {tessage.TessageId} was sent to the endpoint itself in a unit of work that was about to commit: the rows of what it sends the endpoint were written, so this one would have none. Send before the unit of work commits.");
         _admissions.Add((admission, tessage));
      });

      ///<summary>Writes the rows, and takes the places in the line, asynchronously, just before an asynchronous unit of work commits.</summary>
      async Task WriteThemAsync()
      {
         foreach(var (admission, tessage) in TheAdmissionsToWrite())
         {
            await _inbox._storage.SaveTessageSentToItselfAsync(tessage).caf();
            admission.TakeAPlaceInTheLine(tessage);
         }
      }

      ///<summary>Writes the rows, and takes the places in the line, as the unit of work prepares to commit, unless they were before.</summary>
      protected override void OnPrepare()
      {
         foreach(var (admission, tessage) in TheAdmissionsToWrite())
         {
            _inbox._storage.SaveTessageSentToItself(tessage);
            admission.TakeAPlaceInTheLine(tessage);
         }
      }

      ///<summary>The admissions to write now, all or none: none when they were written before. From now on, nothing can be sent the endpoint.</summary>
      IReadOnlyList<(HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself Admission, TransportTessage.InComing Tessage)> TheAdmissionsToWrite() =>
         _inbox._uncommittedUnitsOfWork.Locked(_ =>
         {
            if(_hasWrittenThem) return (IReadOnlyList<(HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself, TransportTessage.InComing)>)[];
            _hasWrittenThem = true;
            return _admissions.ToList();
         });

      protected override void OnCommit() {}
      protected override void OnRollback() {}
   }
}
