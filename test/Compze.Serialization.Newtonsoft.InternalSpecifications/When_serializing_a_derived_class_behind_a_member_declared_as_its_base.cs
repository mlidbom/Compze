using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using static Compze.Must.MustActions;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A value of a derived class behind a member declared as its base class needs its <c>$type</c> to be read back as its own type, which<br/>
/// only a mapped type can have: an unmapped one is refused when written, rather than written as its base class and read back as one.</summary>
public class When_serializing_a_derived_class_behind_a_member_declared_as_its_base : SerializerTest
{
   [PCTSerializer] public void that_is_not_mapped_it_is_refused_when_written_saying_so() =>
      Invoking(() => DocumentSerializer.Serialize(new HoldsAPet { Pet = new UnmappedCat { Name = "Tama", Lives = 9 } })).Must().Throw<Exception>()
                                                                                                                       .Which.ToString().Must().Satisfy(it => it.Contains("UnmappedCat", StringComparison.Ordinal) && it.Contains("is not mapped", StringComparison.Ordinal));

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class Pet
   {
      public string Name { get; set; } = "";
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class UnmappedCat : Pet
   {
      public int Lives { get; set; }
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsAPet
   {
      public Pet? Pet { get; set; }
   }
}
