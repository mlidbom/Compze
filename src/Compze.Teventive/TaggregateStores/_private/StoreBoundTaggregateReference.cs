using Compze.Abstractions;
using Compze.Teventive.TaggregateStores._internal;

namespace Compze.Teventive.TaggregateStores._private;

///<summary>What every <see cref="TaggregateReference{TTaggregate}"/> is, regardless of the requested class: a reference to one taggregate<br/>
/// of one store. Two references are equal when they stand for the same taggregate of the same store.</summary>
abstract class StoreBoundTaggregateReference
{
   private protected StoreBoundTaggregateReference(ITaggregateStore store, EntityId id)
   {
      Store = store;
      Id = id;
   }

   private protected ITaggregateStore Store { get; }

   public EntityId Id { get; }

   public sealed override bool Equals(object? other) => other is StoreBoundTaggregateReference reference && ReferenceEquals(reference.Store, Store) && reference.Id == Id;
   public sealed override int GetHashCode() => Id.GetHashCode();
}
