using Compze.Abstractions;

namespace Compze.Teventive.Taggregates.Tevents;

///<summary>Gets, from a tevent of an entity nested in a taggregate, a tomponent or a query model, the <see cref="EntityId"/> of the entity it<br/>
/// belongs to: the property of the entity's own tevent interface that holds it, which the entity's base class can't know.</summary>
public interface IGetTaggregateEntityTeventEntityId<in TTevent>
{
   ///<summary>The id of the entity <paramref name="tevent"/> belongs to, or null while the entity hasn't yet published it, which sets it.</summary>
   EntityId? GetId(TTevent tevent);
}
