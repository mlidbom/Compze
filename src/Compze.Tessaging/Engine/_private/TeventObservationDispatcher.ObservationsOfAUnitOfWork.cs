using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>What one unit of work publishes for the observers: its tevents, in the order published, which take their places in<br/>
   /// the queues of their observers as it prepares to commit.</summary>
   sealed class ObservationsOfAUnitOfWork : PublicationsInCommitOrder
   {
      readonly TeventObservationDispatcher _dispatcher;
      readonly UnitOfWorkId _unitOfWork;
      readonly List<IPublisherTevent<ITevent>> _tevents;
      readonly List<(ObserverDispatchQueue Queue, QueueInCommitOrder<IReadOnlyList<IPublisherTevent<ITevent>>>.Place Place)> _places = [];
      bool _hasTakenItsPlaces;

      internal ObservationsOfAUnitOfWork(TeventObservationDispatcher dispatcher, UnitOfWorkId unitOfWork, IPublisherTevent<ITevent> firstTevent)
      {
         _dispatcher = dispatcher;
         _unitOfWork = unitOfWork;
         _tevents = [firstTevent];
      }

      ///<summary>Adds <paramref name="tevent"/>, published in the unit of work after those before it. Called within the dispatcher's<br/>
      /// lock of its uncommitted units of work, as <see cref="TakeThePlaces"/> reads them.</summary>
      internal void Add(IPublisherTevent<ITevent> tevent)
      {
         State.Assert(!_hasTakenItsPlaces, $"The {tevent.Tevent.GetType().FullName} was published in a unit of work that had prepared to commit: its tevents had taken their places among the observations, so this one could be observed only out of order. Publish before the unit of work commits.");
         _tevents.Add(tevent);
      }

      protected override void TakeThePlaces()
      {
         var tevents = _dispatcher._uncommittedUnitsOfWork.Update(_ =>
         {
            _hasTakenItsPlaces = true;
            return _tevents.ToList();
         });
         foreach(var queue in _dispatcher.AllQueues())
            if(queue.TakeAPlaceForTheObservationsOf(tevents) is {} place)
               _places.Add((queue, place));
      }

      protected override void Committed()
      {
         try
         {
            _dispatcher.AssertTheObserversCanStillObserve(_tevents[0]);
            foreach(var (queue, place) in _places) queue.Committed(place);
         }
         finally { Leave(); }
      }

      protected override void DidNotCommit()
      {
         try
         {
            foreach(var (queue, place) in _places) queue.Withdrawn(place);
         }
         finally { Leave(); }
      }

      void Leave() => _dispatcher._uncommittedUnitsOfWork.Update(it => it.Remove(_unitOfWork));
   }
}
