using Compze.Abstractions;


namespace Compze.Must.Specifications;

public class When_calling_Must_NotBeSameAs : UniversalTestBase
{
   static readonly Guid TheSameValue = Guid.Parse("10000000-0000-0000-0000-000000000000");

   public class with_two_different_objects_with_the_same_value : When_calling_Must_NotBeSameAs
   {
      [XF] public void it_does_not_throw() => new EntityId(TheSameValue).Must().NotReferenceEqual(new EntityId(TheSameValue));
   }

   public class with_two_references_to_the_same_object : When_calling_Must_NotBeSameAs
   {
      readonly EntityId _actual = EntityId.New();

      [XF] public void it_throws() => Invoking(() => _actual.Must().NotReferenceEqual(_actual))
                                     .Must()
                                     .Throw<AssertionFailedException>();
   }
}
