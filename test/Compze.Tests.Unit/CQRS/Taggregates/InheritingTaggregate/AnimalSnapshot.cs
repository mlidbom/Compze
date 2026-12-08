using Compze.Abstractions;

namespace Compze.Tests.Unit.CQRS.Taggregates.InheritingTaggregate;

///<summary>An animal's whole state, whichever animal's class it is. It doesn't override Equals, which neither a state store nor the<br/>
/// round-trip check needs.</summary>
class AnimalSnapshot
{
   public AnimalSnapshot(EntityId id, DateTimeOffset timeOfBirth)
   {
      Id = id;
      TimeOfBirth = timeOfBirth;
   }

   public EntityId Id { get; }
   public DateTimeOffset TimeOfBirth { get; }
}
