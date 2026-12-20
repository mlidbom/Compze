using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Teventive.TaggregateStores._internal;

namespace Compze.Teventive.TaggregateStores._private;

///<summary>The <see cref="ITaggregateStoreReader"/> and <see cref="ITaggregateStoreBulkReader"/> of a container: queries the store that persists<br/>
/// each class.</summary>
sealed class TaggregateStoreReader : ITaggregateStoreBulkReader
{
   readonly TaggregateStoreRouting _routing;

   internal TaggregateStoreReader(TaggregateStoreRouting routing) => _routing = routing;

   public TTaggregate Get<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate => Lookup<TTaggregate>(id).Taggregate;

   public bool TryGet<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate) where TTaggregate : class, ITaggregate =>
      Lookup<TTaggregate>(id).TryGetTaggregate(out taggregate);

   public ITaggregateReference<TTaggregate> GetReference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      _routing.GetStore(typeof(TTaggregate)).GetReference<TTaggregate>(id);

   public IReadOnlyCollection<ITaggregateReference<TTaggregate>> GetAllReferences<TTaggregate>() where TTaggregate : class, ITaggregate =>
      _routing.GetStore(typeof(TTaggregate)).GetAllReferences<TTaggregate>();

   TaggregateLookup<TTaggregate> Lookup<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      _routing.GetStore(typeof(TTaggregate)).Lookup<TTaggregate>(id);
}
