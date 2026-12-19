using Compze.Internals.Serialization;
using Compze.Must;
using Compze.Tests.Common.Serialization;
using Compze.TypeIdentifiers;
using Compze.xUnitBDD;

namespace Compze.Tests.Integration.Serialization;

///<summary>A value of a type from an assembly declared stable-named, held by a member declared as an interface that another assembly maps,<br/>
/// reads back as its own type: as a type that crosses a process boundary does, named by its .NET name, behind one of Compze's mapped interfaces.</summary>
public class When_serializing_a_stable_named_type_behind_a_mapped_interface
{
   readonly ICompzeSerializer _serializer = ICompzeSerializer.For(new TypeMapBuilder().MapTypesFromAssemblyContaining<IDiscount>()
                                                                                      .UseStableNameStrategyForAssemblyContaining<BlackFridayDiscount>()
                                                                                      .Build());

   [XF] public void it_reads_back_as_its_own_type() =>
      _serializer.Deserialize<HoldsADiscount>(_serializer.Serialize(new HoldsADiscount(new BlackFridayDiscount(30))))
                 .Discount.Must().Satisfy(it => it is BlackFridayDiscount { Percent: 30 });

   class HoldsADiscount(IDiscount discount)
   {
      public IDiscount Discount { get; } = discount;
   }

   class BlackFridayDiscount(int percent) : IDiscount
   {
      public int Percent { get; } = percent;
   }
}
