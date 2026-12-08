using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Threading.Tasks;
using Compze.Teventive.TaggregateStores._internal;

namespace Compze.Teventive.TaggregateStores._private;

///<summary>The <see cref="ITaggregateStoreUpdater"/> of a unit of work's scope: changes the taggregates of each class through the<br/>
/// session of the store that keeps it, in the <see cref="TaggregateUnitOfWork"/> of the ambient transaction.</summary>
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

   public ITaggregateReference<TTaggregate> Reference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate => _reader.Reference<TTaggregate>(id);

   public TTaggregate GetForUpdate<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      TryGetForUpdate(id, out TTaggregate? taggregate) ? taggregate : throw new TaggregateNotFoundException(id);

   public bool TryGetForUpdate<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.AmbientBeginningIt();
      using var call = unitOfWork.Calls.BeginSynchronous();
      return unitOfWork.SessionOf(_routing.StoreKeeping(typeof(TTaggregate))).TryGetForUpdate(id, out taggregate);
   }

   public Task<TTaggregate> GetForUpdateAsync<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      return RequireTaggregateAsync(TryGetForUpdateAsync<TTaggregate>(id));

      async Task<TTaggregate> RequireTaggregateAsync(Task<TTaggregate?> lookup) => await lookup.caf() ?? throw new TaggregateNotFoundException(id);
   }

   public Task<TTaggregate?> TryGetForUpdateAsync<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.AmbientBeginningIt();
      return GetForUpdateDuringCallAsync(unitOfWork.Calls.BeginAsynchronous());

      async Task<TTaggregate?> GetForUpdateDuringCallAsync(IDisposable call)
      {
         using(call)
         {
            var session = unitOfWork.Calls.InSynchronousCallback(() => unitOfWork.SessionOf(_routing.StoreKeeping(typeof(TTaggregate))));
            return await session.TryGetForUpdateAsync<TTaggregate>(id).caf();
         }
      }
   }

   public TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.AmbientBeginningIt();
      using var call = unitOfWork.Calls.BeginSynchronous();
      return unitOfWork.SessionOf(_routing.StoreKeeping(typeof(TTaggregate))).Create<TTaggregate>();
   }

   public void Add(ITaggregate taggregate)
   {
      var unitOfWork = _unitsOfWork.AmbientBeginningIt();
      using var call = unitOfWork.Calls.BeginSynchronous();
      unitOfWork.SessionOf(_routing.StoreKeeping(taggregate.GetType())).Add(taggregate);
   }
}
