using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.TypeIdentifiers.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.TypeIdentifiers.Specifications.In_a_consumers_build;

public class A_type_mapper_that_says_it_maps_every_type_that_can_be_a_value
{
   const string TwoTypes = "namespace Consumer; public class Registered; public class Renamed;";

   [XF] public async Task whose_mappings_are_statements_of_their_own_is_read() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    {
                                                                          map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");
                                                                          map.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22");
                                                                       }
                                                                    """),
                                  TwoTypes)
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task whose_mappings_follow_one_another_in_a_block_with_a_retired_type_read_as_one_of_them_is_read() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    {
                                                                          map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")
                                                                             .ReadRetiredTypeAs<Registered>("5e3d8b0a-7c21-4f6e-b1d9-3a4c2e8f7b33")
                                                                             .Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22");
                                                                       }
                                                                    """),
                                  TwoTypes)
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task that_passes_its_registrar_to_another_method_gets_CompzeTypeIdentifiers0002_there_and_no_type_gets_CompzeTypeIdentifiers0001() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    {
                                                                          map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");
                                                                          MapTheRest(map);
                                                                       }

                                                                       static void MapTheRest(IAssemblyTypeMappingRegistrar map) => map.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22");
                                                                    """),
                                  TwoTypes)
                            .Warnings())
     .Must().SequenceEqual(["CompzeTypeIdentifiers0002 at map"]);

   [XF] public async Task that_passes_the_registrar_a_call_returns_to_another_method_gets_CompzeTypeIdentifiers0002_at_that_call() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    => MapTheRest(map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11"));

                                                                       static void MapTheRest(IAssemblyTypeMappingRegistrar map) => map.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22");
                                                                    """),
                                  TwoTypes)
                            .Warnings())
     .Must().SequenceEqual(["""CompzeTypeIdentifiers0002 at map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""]);

   [XF] public async Task that_gives_MapOpenGeneric_a_type_that_is_no_typeof_gets_CompzeTypeIdentifiers0002_at_that_call() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    {
                                                                          var page = typeof(Page<>);
                                                                          map.MapOpenGeneric(page, "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");
                                                                       }
                                                                    """),
                                  "namespace Consumer; public class Page<TItem>;")
                            .Warnings())
     .Must().SequenceEqual(["""CompzeTypeIdentifiers0002 at map.MapOpenGeneric(page, "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""]);

   [XF] public async Task that_maps_a_type_parameter_gets_CompzeTypeIdentifiers0002_at_that_call() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    {
                                                                          MapIt<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");

                                                                          void MapIt<TType>(string id) => map.Map<TType>(id);
                                                                       }
                                                                    """),
                                  "namespace Consumer; public class Registered;")
                            .Warnings())
     .Must().SequenceEqual(["CompzeTypeIdentifiers0002 at map.Map<TType>(id)"]);

   [XF] public async Task declared_in_another_assembly_gets_CompzeTypeIdentifiers0002_at_the_attribute_that_names_it() =>
      (await ConsumerProject.With("""
                                  using Compze.TypeIdentifiers;

                                  [assembly: AssemblyTypeMapper(typeof(Elsewhere.TypeIds), MapsEveryTypeThatCanBeAValue = true)]
                                  """,
                                  "namespace Consumer; public class Registered;",
                                  otherAssembly: """
                                                 using Compze.TypeIdentifiers;

                                                 namespace Elsewhere;

                                                 public class TypeIds : IAssemblyTypeMapper
                                                 {
                                                    public void Map(IAssemblyTypeMappingRegistrar map) {}
                                                 }
                                                 """)
                            .Warnings())
     .Must().SequenceEqual(["CompzeTypeIdentifiers0002 at AssemblyTypeMapper(typeof(Elsewhere.TypeIds), MapsEveryTypeThatCanBeAValue = true)"]);

   [XF] public async Task that_can_not_be_read_gets_a_warning_that_says_what_it_can_not_tell_and_how_to_write_the_mappings() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                    => MapTheRest(map);

                                                                       static void MapTheRest(IAssemblyTypeMappingRegistrar map) => map.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22");
                                                                    """),
                                  TwoTypes)
                            .WarningMessages())
     .Must().SequenceEqual([
                              "'TypeIds' says it maps every type of its assembly that can be a value, but this analyzer can't tell which types it maps: the registrar, 'map', goes on to other code, which may map types this analyzer doesn't see. "
                            + "So it warns of no type that has no type id. "
                            + "It reads the mapper's Map method's calls on its registrar, such as map.Map<TheType>(\"…\") and map.MapOpenGeneric(typeof(TheType<>), \"…\"), one after the other or as statements of their own: write the mappings so."
                           ]);
}
