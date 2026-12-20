using Compze.Contracts;
using Compze.Contracts.Exceptions;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;
using Compze.Internals.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>What one unit of work publishes for the observers: its tevents, in the order published, which take their places in<br/>
   /// the queues of their observers as it prepares to commit, and in the queue of each dynamic observer created while its commit is<br/>
   /// under way, until its transaction has completed.</summary>
   sealed class ObservationsOfAUnitOfWork : CommitOrderedPublications
   {
      readonly TeventObservationDispatcher _dispatcher;
      readonly List<IPublisherTevent<ITevent>> _tevents;
      readonly List<ObserverDispatchQueue.PlaceOfAUnitOfWork> _places = [];
      bool _hasTakenItsPlaces;

      internal ObservationsOfAUnitOfWork(TeventObservationDispatcher dispatcher, UnitOfWorkId unitOfWork, IPublisherTevent<ITevent> firstTevent)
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
         State.Assert(!_hasTakenItsPlaces, $"The {tevent.Tevent.GetType().FullName} was published in a unit of work that had prepared to commit: its tevents had taken their places among the observations, so this one could be observed only out of order. Publish before the unit of work commits.");
         _tevents.Add(tevent);
      }

      protected override void EnqueuePendingPublications() => _dispatcher._uncommittedUnitsOfWork.Update(it =>
      {
         _hasTakenItsPlaces = true;
         TakeThePlacesIn(_dispatcher.AllQueues());
         it.CommitBegan(this);
      });

      ///<summary>Takes the places of its tevents in <paramref name="queues"/>, in the order published: in every queue there is as it<br/>
      /// prepares to commit, and in each queue created while its commit is under way. Called within the dispatcher's lock of its<br/>
      /// uncommitted units of work, as is all else that reads or changes its places until its commit has ended.</summary>
      internal void TakeThePlacesIn(IEnumerable<ObserverDispatchQueue> queues)
      {
         foreach(var queue in queues)
            if(queue.TakeAPlaceForTheObservationsOf(_tevents) is {} place)
               _places.Add(place);
      }

      protected override void OnTransactionCommitted()
      {
         var places = ThePlacesAsItsCommitEnds();
         try
         {
            if(!CanDispatchOrReportFailureAfterCommit()) return;
            foreach(var place in places) place.Committed();
         }
         finally { Leave(); }
      }

      bool CanDispatchOrReportFailureAfterCommit()
      {
         try
         {
            _dispatcher.AssertTheObserversCanStillObserve(_tevents[0]);
            return true;
         }
         catch(StateAssertionFailedException failure)
         {
            //bug: When the caller owns the transaction there is no runner to report the failure after cleanup.
            //   Throwing here skips later Transaction.TransactionCompleted handlers, including connection disposal.
            if(!UnitOfWork.TryReportAfterCommit(failure)) throw;
            return false;
         }
      }

      protected override void OnTransactionNotCommitted()
      {
         var places = ThePlacesAsItsCommitEnds();
         try
         {
            foreach(var place in places) place.Withdrawn();
         }
         finally { Leave(); }
      }

      ///<summary>Ends its commit, so that no queue created from now on takes a place for it, and answers the places it has taken.</summary>
      IReadOnlyList<ObserverDispatchQueue.PlaceOfAUnitOfWork> ThePlacesAsItsCommitEnds() =>
         _dispatcher._uncommittedUnitsOfWork.Update(it =>
         {
            it.CommitEnded(this);
            return _places.ToList();
         });

      void Leave() => _dispatcher._uncommittedUnitsOfWork.Update(it => it.Remove(UnitOfWork));
   }
}
