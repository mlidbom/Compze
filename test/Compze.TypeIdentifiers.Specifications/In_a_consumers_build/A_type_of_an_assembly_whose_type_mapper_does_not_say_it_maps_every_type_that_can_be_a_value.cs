using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.TypeIdentifiers.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.TypeIdentifiers.Specifications.In_a_consumers_build;

public class A_type_of_an_assembly_whose_type_mapper_does_not_say_it_maps_every_type_that_can_be_a_value
{
   [XF] public async Task that_the_mapper_does_not_map_gets_no_warning_where_the_mapper_does_not_say_it() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("{ }", sayingItMapsEveryTypeThatCanBeAValue: ""),
                                  "namespace Consumer; public class Registered;")
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task that_the_mapper_does_not_map_gets_no_warning_where_the_mapper_says_it_is_false() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("{ }", sayingItMapsEveryTypeThatCanBeAValue: ", MapsEveryTypeThatCanBeAValue = false"),
                                  "namespace Consumer; public class Registered;")
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task gets_no_warning_where_the_assembly_declares_no_type_mapper() =>
      (await ConsumerProject.With("namespace Consumer; class NoMapper;", "namespace Consumer; public class Registered;")
                            .Warnings())
     .Must().BeEmpty();
}
