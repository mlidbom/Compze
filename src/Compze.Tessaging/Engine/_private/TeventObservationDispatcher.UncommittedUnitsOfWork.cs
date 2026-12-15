using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>The units of work that have published tevents for the observers, and have yet to commit or withdraw their places in the<br/>
   /// queues. Among them, those whose commit is under way, in the order they took their places: they have taken them as they<br/>
   /// prepared to commit, and their transactions have yet to complete. A queue created meanwhile takes a place for each.</summary>
   sealed class UncommittedUnitsOfWork
   {
      readonly Dictionary<UnitOfWorkId, ObservationsOfAUnitOfWork> _byUnitOfWork = new();
      readonly List<ObservationsOfAUnitOfWork> _commitsUnderWay = [];

      internal IReadOnlyCollection<UnitOfWorkId> UnitsOfWork => _byUnitOfWork.Keys;

      ///<summary>The units of work whose commit is under way, in the order they took their places in the queues.</summary>
      internal IReadOnlyList<ObservationsOfAUnitOfWork> CommitsUnderWay => _commitsUnderWay;

      internal ObservationsOfAUnitOfWork? Of(UnitOfWorkId unitOfWork) => _byUnitOfWork.GetValueOrDefault(unitOfWork);

      internal void Add(ObservationsOfAUnitOfWork unitOfWork) => _byUnitOfWork.Add(unitOfWork.UnitOfWork, unitOfWork);

      ///<summary><paramref name="unitOfWork"/> has taken its places in the queues, as it prepares to commit.</summary>
      internal void CommitBegan(ObservationsOfAUnitOfWork unitOfWork)
      {
         Invariant.Assert(!_commitsUnderWay.Contains(unitOfWork), () => "A unit of work takes its places in the queues once.");
         _commitsUnderWay.Add(unitOfWork);
      }

      ///<summary>The transaction of <paramref name="unitOfWork"/> has completed, whether it committed or not: no queue takes a place for<br/>
      /// it any more. A unit of work that never prepared to commit had no commit under way.</summary>
      internal void CommitEnded(ObservationsOfAUnitOfWork unitOfWork) => _commitsUnderWay.Remove(unitOfWork);

      ///<summary><paramref name="unitOfWork"/> has committed or withdrawn its places in the queues.</summary>
      internal void Remove(UnitOfWorkId unitOfWork) => _byUnitOfWork.Remove(unitOfWork);
   }
}
