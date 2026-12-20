using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Threading.Tasks;
using Compze.Teventive.TaggregateStores._internal;

namespace Compze.Teventive.TaggregateStores._private;

///<summary>The <see cref="ITaggregateStoreUpdater"/> of a unit of work's scope: changes the taggregates of each class through the<br/>
/// session of the store that persists it, in the <see cref="TaggregateUnitOfWork"/> of the ambient transaction.</summary>
sealed class TaggregateStoreUpdater : ITaggregateStoreUpdater
{
   readonly TaggregateStoreRouting _routing;
   readonly TaggregateUnitsOfWork _unitsOfWork;
   readonly TaggregateStoreReader _reader;

   internal TaggregateStoreUpdater(TaggregateStoreRouting routing, TaggregateUnitsOfWork unitsOfWork, TaggregateStoreReader reader)
   {
      _routing = routing;
      _unitsOfWork = unitsOfWork;
      _reader = reader;
   }

   public TTaggregate Get<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate => _reader.Get<TTaggregate>(id);

   public bool TryGet<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate) where TTaggregate : class, ITaggregate =>
      _reader.TryGet(id, out taggregate);

   public ITaggregateReference<TTaggregate> GetReference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate => _reader.GetReference<TTaggregate>(id);

   public TTaggregate GetForUpdate<TTaggregate>(EntityId id, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate =>
      LookupForUpdate<TTaggregate>(id, cancellationToken).Taggregate;

   public bool TryGetForUpdate<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate =>
      LookupForUpdate<TTaggregate>(id, cancellationToken).TryGetTaggregate(out taggregate);

   public Task<TTaggregate> GetForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate
   {
      return GetTaggregateAsync(LookupForUpdateAsync<TTaggregate>(id, cancellationToken));

      static async Task<TTaggregate> GetTaggregateAsync(Task<TaggregateLookup<TTaggregate>> lookup) => (await lookup.caf()).Taggregate;
   }

   public Task<TTaggregate?> TryGetForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate
   {
      return FindTaggregateAsync(LookupForUpdateAsync<TTaggregate>(id, cancellationToken));

      static async Task<TTaggregate?> FindTaggregateAsync(Task<TaggregateLookup<TTaggregate>> lookup) => (await lookup.caf()).TaggregateOrNull;
   }

   ///<remarks>A get for update that <paramref name="cancellationToken"/> cancels rolls the unit of work back: see<br/>
   /// <see cref="TaggregateUnitOfWork.RollBackOnCancellation"/>.</remarks>
   TaggregateLookup<TTaggregate> LookupForUpdate<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.GetOrCreateAmbientUnitOfWork();
      using var call = unitOfWork.Calls.BeginSynchronous();
      try
      {
         return unitOfWork.GetOrCreateSession(_routing.GetStore(typeof(TTaggregate))).LookupForUpdate<TTaggregate>(id, cancellationToken);
      }
      catch(OperationCanceledException cancelled) when(cancellationToken.IsCancellationRequested)
      {
         unitOfWork.RollBackOnCancellation(cancelled);
         throw;
      }
   }

   ///<remarks>Begins the unit of work, and the call, before it returns its task: a call that can't begin, such as one outside a<br/>
   /// transaction or one that overlaps another, throws at once, not from the task.</remarks>
   Task<TaggregateLookup<TTaggregate>> LookupForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.GetOrCreateAmbientUnitOfWork();
      return LookupDuringCallAsync(unitOfWork.Calls.BeginAsynchronous());

      async Task<TaggregateLookup<TTaggregate>> LookupDuringCallAsync(IDisposable call)
      {
         using(call)
         {
            var session = unitOfWork.Calls.InSynchronousCallback(() => unitOfWork.GetOrCreateSession(_routing.GetStore(typeof(TTaggregate))));
            try
            {
               return await session.LookupForUpdateAsync<TTaggregate>(id, cancellationToken).caf();
            }
            catch(OperationCanceledException cancelled) when(cancellationToken.IsCancellationRequested)
            {
               unitOfWork.RollBackOnCancellation(cancelled);
               throw;
            }
         }
      }
   }

   public TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.GetOrCreateAmbientUnitOfWork();
      using var call = unitOfWork.Calls.BeginSynchronous();
      return unitOfWork.GetOrCreateSession(_routing.GetStore(typeof(TTaggregate))).Create<TTaggregate>();
   }
}
