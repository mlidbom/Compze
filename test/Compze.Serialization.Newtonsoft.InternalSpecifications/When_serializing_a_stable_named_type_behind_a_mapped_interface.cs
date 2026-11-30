using Compze.Abstractions.Serialization._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Tests.Common.Serialization;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A value of a type from an assembly declared stable-named, held by a member declared as an interface that another assembly maps,<br/>
/// reads back as its own type: as a type that crosses a process boundary does, named by its .NET name, behind one of Compze's mapped interfaces.</summary>
public class When_serializing_a_stable_named_type_behind_a_mapped_interface : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;

   public When_serializing_a_stable_named_type_behind_a_mapped_interface()
   {
#pragma warning disable CA2000 // We are disposing this disposable in DisposeInternal
      _container = DIContainer.Microsoft
                             .CreateTestingContainerBuilder()
                             ._mutate(it => SerializerTest.RegisterSerializers(it.Registrar, PCTSerializerAttribute.Serializer)
                                                          .RequireMappedTypesFromAssemblyContaining<IDiscount>()
                                                          .RequireStableTypeNamesFromAssemblyContaining<BlackFridayDiscount>())
                             .Build();
#pragma warning restore CA2000
   }

   IDocumentDbSerializer Serializer => _container.RootResolver.Resolve<IDocumentDbSerializer>();

   [PCTSerializer] public void it_reads_back_as_its_own_type() =>
      Serializer.Deserialize<HoldsADiscount>(Serializer.Serialize(new HoldsADiscount(new BlackFridayDiscount(30))))
                .Discount.Must().Satisfy(it => it is BlackFridayDiscount { PercentOff: 30 });

   protected override void DisposeInternal() => _container.Dispose();

   class HoldsADiscount(IDiscount discount)
   {
      public IDiscount Discount { get; } = discount;
   }

   class BlackFridayDiscount(int percentOff) : IDiscount
   {
      public int PercentOff { get; } = percentOff;
   }
}
