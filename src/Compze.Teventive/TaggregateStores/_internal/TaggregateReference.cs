using Compze.Abstractions;
using Compze.Teventive.TaggregateStores._private;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>The <see cref="ITaggregateReference{TTaggregate}"/> of a taggregate of one store: queries the store for <see cref="Current"/>.<br/>
/// Equal to every reference to the same taggregate of the same store, regardless of the requested class.</summary>
sealed class TaggregateReference<TTaggregate> : StoreBoundTaggregateReference, ITaggregateReference<TTaggregate> where TTaggregate : class, ITaggregate
{
   internal TaggregateReference(ITaggregateStore store, EntityId id) : base(store, id) {}

   public TTaggregate? CurrentOrNull => Store.Lookup<TTaggregate>(Id).TaggregateOrNull;
   public TTaggregate Current => Store.Lookup<TTaggregate>(Id).Taggregate;
}
