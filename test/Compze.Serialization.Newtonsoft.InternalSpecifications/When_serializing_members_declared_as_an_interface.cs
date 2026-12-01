using Compze.Serialization.Newtonsoft.InternalSpecifications.OriginalTypes;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>Values that a member declares as an interface read back as their own types: a class with no derived types, and a class with<br/>
/// derived types of its own, such as <see cref="TypeA"/>, whose own type isn't among them.</summary>
public class When_serializing_members_declared_as_an_interface : SerializerTest
{
   [PCTSerializer] public void each_value_reads_back_as_its_own_type() =>
      DocumentSerializer.Deserialize<HoldsValuesDeclaredAsAnInterface>(DocumentSerializer.Serialize(new HoldsValuesDeclaredAsAnInterface([new TypeA(), new TypeA.TypeAA(), new TypeB()])))
                        .Values.Select(it => it.GetType()).Must().SequenceEqual([typeof(TypeA), typeof(TypeA.TypeAA), typeof(TypeB)]);

   class HoldsValuesDeclaredAsAnInterface(IReadOnlyList<IHoldsATypeName> values)
   {
      public IReadOnlyList<IHoldsATypeName> Values { get; } = values;
   }
}
