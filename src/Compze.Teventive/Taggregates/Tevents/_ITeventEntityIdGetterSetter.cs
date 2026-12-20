using Compze.Abstractions;

namespace Compze.Teventive.Taggregates.Tevents;

///<summary>Gets and sets the <see cref="EntityId"/> of the entity a tevent of an entity nested in a taggregate or a tomponent belongs to. The entity<br/>
/// sets it on each tevent it publishes that doesn't carry it yet.</summary>
public interface ITeventEntityIdGetterSetter<in TTeventImplementation, in TTevent> : ITeventEntityIdGetter<TTevent>
{
   //Refactor: Consider removing this interface and having the taggregate component|entity pass actions as a constructor arguments to its base class instead.
   //   An id property that Compze declares on the tevent can't replace it: a tevent of an entity nested in another entity carries both entities' ids.

   ///<summary>Sets <paramref name="id"/> as the id of the entity <paramref name="tevent"/> belongs to.</summary>
   void SetEntityId(TTeventImplementation tevent, EntityId id);
}
