using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing.Specifications.TheConsumersStores;

namespace Compze.Serialization.Testing.Specifications;

public class When_a_classes_snapshots_are_listed_by_its_TypeId_and_its_assembly_is_declared_to_no_type_map : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_a_classes_snapshots_are_listed_by_its_TypeId_and_its_assembly_is_declared_to_no_type_map() =>
      _failure = Invoking(() => ISerializationSamples.FromFolder(SamplesFolder.FullName, [typeof(Cat).Assembly], stores => stores.CatStore()).Cat(TomsSnapshot))
                   .Must().Throw<Exception>().Which.Message;

   [XF] public void listing_it_fails_naming_the_class() => _failure.Must().Contain(typeof(Cat).FullName!);

   [XF] public void the_failure_says_to_map_the_class_and_declare_its_assembly() =>
      _failure.Must().Contain($"map.Map<{nameof(Cat)}>").Contain($"MapTypesFromAssemblyContaining<{nameof(Cat)}>");
}
