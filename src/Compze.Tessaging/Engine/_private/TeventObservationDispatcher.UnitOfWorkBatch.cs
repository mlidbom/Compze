using Compze.Internals.Contracts;
using Compze.Internals.Contracts.Exceptions;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;
using Compze.Internals.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>One unit of work's tevents in publication order. Each matching observer queue gets a pending<br/>
   /// position during preparation or when a dynamic observer registers while the commit is pending.</summary>
   sealed class UnitOfWorkBatch : CommitOrderedPublications
   {
      readonly TeventObservationDispatcher _dispatcher;
      readonly List<IPublisherTevent<ITevent>> _tevents;
      readonly List<ObserverDispatchQueue.UnitOfWorkPosition> _positions = [];
      bool _isPrepared;

      internal UnitOfWorkBatch(TeventObservationDispatcher dispatcher, UnitOfWorkId unitOfWork, IPublisherTevent<ITevent> firstTevent)
      {
         _dispatcher = dispatcher;
         UnitOfWork = unitOfWork;
         _tevents = [firstTevent];
      }

      internal UnitOfWorkId UnitOfWork { get; }

      ///<summary>Adds <paramref name="tevent"/>, published in the unit of work after those before it. Called within the dispatcher's<br/>
      /// lock of its uncommitted units of work, as <see cref="EnqueuePendingPublications"/> reads them.</summary>
      internal void Add(IPublisherTevent<ITevent> tevent)
      {
         State.Assert(!_isPrepared, $"The {tevent.Tevent.GetType().FullName} was published in a unit of work that had prepared to commit: its tevents already had queue positions, so this one could be observed only out of order. Publish before the unit of work commits.");
         _tevents.Add(tevent);
      }

      protected override void EnqueuePendingPublications() => _dispatcher._uncommittedUnitsOfWork.Update(it =>
      {
         _isPrepared = true;
         EnqueuePendingObservations(_dispatcher.GetAllQueues());
         it.StartCommit(this);
      });

      ///<summary>Enqueues pending observations in matching <paramref name="queues"/> while the dispatcher holds<br/>
      /// the lock on uncommitted units of work. This also covers new queues created during commit.</summary>
      internal void EnqueuePendingObservations(IEnumerable<ObserverDispatchQueue> queues)
      {
         foreach(var queue in queues)
            if(queue.EnqueuePendingObservations(_tevents) is {} position)
               _positions.Add(position);
      }

      protected override void OnTransactionCommitted()
      {
         var positions = CompleteCommitAndGetPositions();
         try
         {
            if(!CanDispatchOrReportFailureAfterCommit()) return;
            foreach(var position in positions) position.Commit();
         }
         finally { RemoveBatch(); }
      }

      bool CanDispatchOrReportFailureAfterCommit()
      {
         try
         {
            _dispatcher.AssertDispatchAllowed(_tevents[0]);
            return true;
         }
         catch(StateAssertionFailedException failure)
         {
            //bug: When the caller owns the transaction there is no runner to report the failure after cleanup.
            //   Throwing here skips later Transaction.TransactionCompleted handlers, including connection disposal.
            if(!UnitOfWork.TryReportPostCommitFailure(failure)) throw;
            return false;
         }
      }

      protected override void OnTransactionNotCommitted()
      {
         var positions = CompleteCommitAndGetPositions();
         try
         {
            foreach(var position in positions) position.Withdraw();
         }
         finally { RemoveBatch(); }
      }

      ///<summary>Ends commit tracking and returns the positions to commit or withdraw. New queues can no longer join.</summary>
      IReadOnlyList<ObserverDispatchQueue.UnitOfWorkPosition> CompleteCommitAndGetPositions() =>
         _dispatcher._uncommittedUnitsOfWork.Update(it =>
         {
            it.EndCommit(this);
            return _positions.ToList();
         });

      void RemoveBatch() => _dispatcher._uncommittedUnitsOfWork.Update(it => it.Remove(UnitOfWork));
   }
}
