using Compze.Internals.Contracts;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>Tracks published batches until their queue positions are committed or withdrawn. Each new queue<br/>
   /// also receives observations from pending commits in preparation order.</summary>
   sealed class UncommittedUnitsOfWork
   {
      readonly Dictionary<UnitOfWorkId, UnitOfWorkBatch> _byUnitOfWork = new();
      readonly List<UnitOfWorkBatch> _pendingCommits = [];

      internal IReadOnlyCollection<UnitOfWorkId> UnitsOfWork => _byUnitOfWork.Keys;

      ///<summary>The units of work whose commit is under way, in queue order.</summary>
      internal IReadOnlyList<UnitOfWorkBatch> PendingCommits => _pendingCommits;

      internal UnitOfWorkBatch? FindBatch(UnitOfWorkId unitOfWork) => _byUnitOfWork.GetValueOrDefault(unitOfWork);

      internal void Add(UnitOfWorkBatch unitOfWork) => _byUnitOfWork.Add(unitOfWork.UnitOfWork, unitOfWork);

      ///<summary><paramref name="unitOfWork"/> has enqueued its pending observations, as it prepares to commit.</summary>
      internal void StartCommit(UnitOfWorkBatch unitOfWork)
      {
         Invariant.Assert(!_pendingCommits.Contains(unitOfWork), () => "A unit of work enqueues pending observations only once per queue.");
         _pendingCommits.Add(unitOfWork);
      }

      ///<summary>The transaction of <paramref name="unitOfWork"/> has completed, whether it committed or not: no new queue receives observations from<br/>
      /// it any more. A unit of work that never prepared to commit had no commit under way.</summary>
      internal void EndCommit(UnitOfWorkBatch unitOfWork) => _pendingCommits.Remove(unitOfWork);

      ///<summary><paramref name="unitOfWork"/> has committed or withdrawn its queue positions.</summary>
      internal void Remove(UnitOfWorkId unitOfWork) => _byUnitOfWork.Remove(unitOfWork);
   }
}
