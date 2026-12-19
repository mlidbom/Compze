using Compze.Serialization.SystemTextJson._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.TypeIdentifiers.DependencyInjection;
using static Compze.Must.MustActions;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>Containers that declare the same type mappings write and read values alike, and each container writes and reads by its own<br/>
/// declarations: in each case the first container has written a value, and so built what its serializers write with, before the second<br/>
/// container is composed.</summary>
public class When_two_containers_declare_type_mappings : UniversalTestBase
{
   readonly List<IDependencyInjectionContainer> _containers = [];
   static readonly HoldsAValue AParcelOfBooks = new(new Parcel("books"));

   private protected CompzesSystemTextJsonSerializer AContainersSerializer(Func<IComponentRegistrar, IComponentRegistrar> declarations)
   {
#pragma warning disable CA2000 // We are disposing this disposable in DisposeInternal
      var container = DIContainer.Microsoft
                                 .CreateTestingContainerBuilder()
                                 ._mutate(it => declarations(SerializerTest.RegisterSerializers(it.Registrar)))
                                 .Build();
#pragma warning restore CA2000
      _containers.Add(container);
      return container.RootResolver.Resolve<CompzesSystemTextJsonSerializer>();
   }

   static IComponentRegistrar MappingThisAssembly(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<Parcel>();
   static IComponentRegistrar MappingNothingMore(IComponentRegistrar registrar) => registrar;

   protected override void DisposeInternal() => _containers.ForEach(it => it.Dispose());

   public class that_are_alike : When_two_containers_declare_type_mappings
   {
      readonly CompzesSystemTextJsonSerializer _second;
      readonly string _writtenByTheFirst;
      readonly string _writtenByTheSecond;

      public that_are_alike()
      {
         _writtenByTheFirst = AContainersSerializer(MappingThisAssembly).Serialize(AParcelOfBooks);
         _second = AContainersSerializer(MappingThisAssembly);
         _writtenByTheSecond = _second.Serialize(AParcelOfBooks);
      }

      [XF] public void the_second_writes_a_value_as_the_first_did() => _writtenByTheSecond.Must().Be(_writtenByTheFirst);

      [XF] public void the_second_reads_back_the_value_the_first_wrote()
         => _second.Deserialize<HoldsAValue>(_writtenByTheFirst).Value.Must().Satisfy(it => it is Parcel { Contents: "books" });
   }

   public class where_only_the_first_maps_the_type_of_a_value : When_two_containers_declare_type_mappings
   {
      readonly CompzesSystemTextJsonSerializer _second;
      readonly string _writtenByTheFirst;

      public where_only_the_first_maps_the_type_of_a_value()
      {
         _writtenByTheFirst = AContainersSerializer(MappingThisAssembly).Serialize(AParcelOfBooks);
         _second = AContainersSerializer(MappingNothingMore);
      }

      [XF] public void the_second_refuses_to_write_the_value_naming_its_type()
         => Invoking(() => _second.Serialize(AParcelOfBooks)).Must().Throw<Exception>().Which.ToString().Must().Contain(nameof(Parcel));

      [XF] public void the_second_refuses_to_read_the_value_the_first_wrote()
         => Invoking(() => _second.Deserialize<HoldsAValue>(_writtenByTheFirst)).Must().Throw<Exception>();
   }

   public class where_only_the_second_maps_the_type_of_a_value : When_two_containers_declare_type_mappings
   {
      readonly CompzesSystemTextJsonSerializer _second;
      readonly string _writtenByTheSecond;

      public where_only_the_second_maps_the_type_of_a_value()
      {
         AContainersSerializer(MappingNothingMore).Serialize(new Parcel("a parcel written as it is declared, which needs no type id"));
         _second = AContainersSerializer(MappingThisAssembly);
         _writtenByTheSecond = _second.Serialize(AParcelOfBooks);
      }

      [XF] public void the_second_writes_the_value_with_the_GUID_its_type_is_mapped_to() => _writtenByTheSecond.Must().Contain(Parcel.Guid);

      [XF] public void the_second_reads_back_the_value_it_wrote()
         => _second.Deserialize<HoldsAValue>(_writtenByTheSecond).Value.Must().Satisfy(it => it is Parcel { Contents: "books" });
   }

   public class HoldsAValue(object value)
   {
      public object Value { get; } = value;
   }

   public class Parcel(string contents)
   {
      internal const string Guid = "79291f25-20d2-4d8e-8ec9-327b251f731e";
      public string Contents { get; } = contents;
   }
}
