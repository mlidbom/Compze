using System.Reflection;
using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.TypeIdentifiers.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.TypeIdentifiers.Specifications.In_a_consumers_build;

public class The_code_fix_of_a_type_that_has_no_type_id
{
   const string RegisteredAndRenamed = "namespace Consumer; public class Registered; public class Renamed;";

   [XF] public async Task is_offered_as_mapping_the_type_to_a_new_type_id() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""), RegisteredAndRenamed)
                            .TheFixesOfferedFor("Renamed"))
     .Must().SequenceEqual(["Map 'Renamed' to a new type id"]);

   [XF] public async Task is_not_offered_for_a_type_the_mapper_can_not_name() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Outer>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Outer { class Hidden; }")
                            .TheFixesOfferedFor("Hidden"))
     .Must().BeEmpty();

   [XF] public async Task adds_a_line_that_maps_the_type_to_a_new_GUID_before_the_last_mapping_of_mappings_on_lines_of_their_own() =>
      LinesAdded.WithEachGuidAsAPlaceholder(await (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""",
                                                                                                                              """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                                                                              RegisteredAndRenamed + " public class Deleted;")
                                                                        .AfterTheFixOf("Deleted"))
                                              .TheMapper())
                .Must().Be("""
                           using Compze.TypeIdentifiers;

                           [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]

                           namespace Consumer;

                           class TypeIds : IAssemblyTypeMapper
                           {
                              public void Map(IAssemblyTypeMappingRegistrar map) => map
                                 .Map<Registered>("<GUID>")
                                 .Map<Deleted>("<GUID>")
                                 .Map<Renamed>("<GUID>");
                           }
                           """);

   const string AMapperWithCommentsTabsABlankLineARetiredTypeAndLineBreaksOfCRLF =
      "using Compze.TypeIdentifiers;\r\n"
    + "\r\n"
    + "[assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]\r\n"
    + "\r\n"
    + "namespace Consumer;\r\n"
    + "\r\n"
    + "// The ids of the consumer's types: each GUID written once, and never changed.\r\n"
    + "class TypeIds : IAssemblyTypeMapper\r\n"
    + "{\r\n"
    + "\tpublic void Map(IAssemblyTypeMappingRegistrar map)\r\n"
    + "\t{\r\n"
    + "\t\tmap  .Map<Registered>( \"9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11\" )   // the first\r\n"
    + "\t\t     .MapOpenGeneric(typeof(Page<>),\"2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22\")\r\n"
    + "\r\n"
    + "\t\t     /* Registered once had a type of its own */ .ReadRetiredTypeAs<Registered>(\"5e3d8b0a-7c21-4f6e-b1d9-3a4c2e8f7b33\")\r\n"
    + "\t\t     // the last\r\n"
    + "\t\t     .Map<Renamed>(\"7d4c1e2b-9a8f-4e3d-b6c5-1f0e2d3c4b44\")\r\n"
    + "\t\t     ;\r\n"
    + "\t}\r\n"
    + "}\r\n";

   [XF] public async Task keeps_every_line_of_a_mapper_with_comments_tabs_a_blank_line_a_retired_type_and_line_breaks_of_CR_LF_byte_for_byte_and_adds_one() =>
      LinesAdded.To(AMapperWithCommentsTabsABlankLineARetiredTypeAndLineBreaksOfCRLF,
                    await (await ConsumerProject.With(AMapperWithCommentsTabsABlankLineARetiredTypeAndLineBreaksOfCRLF,
                                                      RegisteredAndRenamed + " public class Page<TItem>; public class Deleted;")
                                                .AfterTheFixOf("Deleted"))
                      .TheMapper())
               ?.Select(LinesAdded.WithEachGuidAsAPlaceholder)
                .Must().SequenceEqual(["\t\t     .Map<Deleted>(\"<GUID>\")\r\n"]);

   [XF] public async Task maps_a_generic_type_with_MapOpenGeneric_given_typeof_of_it() =>
      LinesAdded.To(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""", """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                    await (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""", """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                                                      RegisteredAndRenamed + " public class Page<TItem, TKey>;")
                                                .AfterTheFixOf("Page"))
                      .TheMapper())
               ?.Select(LinesAdded.WithEachGuidAsAPlaceholder)
                .Must().SequenceEqual(["      .MapOpenGeneric(typeof(Page<,>), \"<GUID>\")\n"]);

   [XF] public async Task maps_a_type_nested_in_a_generic_type_with_MapOpenGeneric_given_typeof_of_it() =>
      LinesAdded.To(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".MapOpenGeneric(typeof(Page<>), "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""", """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                    await (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".MapOpenGeneric(typeof(Page<>), "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""", """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                                                      "namespace Consumer; public class Renamed; public class Page<TItem> { public class Line; }")
                                                .AfterTheFixOf("Line"))
                      .TheMapper())
               ?.Select(LinesAdded.WithEachGuidAsAPlaceholder)
                .Must().SequenceEqual(["      .MapOpenGeneric(typeof(Page<>.Line), \"<GUID>\")\n"]);

   [XF] public async Task names_a_type_whose_namespace_the_mappers_file_does_not_import_with_its_namespace() =>
      LinesAdded.To(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""", """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                    await (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""", """.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                                                      "namespace Consumer { public class Registered; public class Renamed; } namespace Consumer.Billing { public class Invoiced; }")
                                                .AfterTheFixOf("Invoiced"))
                      .TheMapper())
               ?.Select(LinesAdded.WithEachGuidAsAPlaceholder)
                .Must().SequenceEqual(["      .Map<Billing.Invoiced>(\"<GUID>\")\n"]);

   [XF] public async Task adds_a_statement_after_the_last_where_the_mappings_are_statements_of_their_own() =>
      LinesAdded.WithEachGuidAsAPlaceholder(await (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                                                                {
                                                                                                                      map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");
                                                                                                                      map.Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22"); // renamed from Changed
                                                                                                                   }
                                                                                                                """),
                                                                              RegisteredAndRenamed + " public class Deleted;")
                                                                        .AfterTheFixOf("Deleted"))
                                              .TheMapper())
                .Must().Be("""
                           using Compze.TypeIdentifiers;

                           [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]

                           namespace Consumer;

                           class TypeIds : IAssemblyTypeMapper
                           {
                              public void Map(IAssemblyTypeMappingRegistrar map) {
                                 map.Map<Registered>("<GUID>");
                                 map.Map<Renamed>("<GUID>"); // renamed from Changed
                                 map.Map<Deleted>("<GUID>");
                              }
                           }
                           """);

   [XF] public async Task adds_the_call_after_the_last_on_a_line_of_its_own_lined_up_under_the_first_where_the_mappings_are_on_one_line() =>
      LinesAdded.WithEachGuidAsAPlaceholder(await (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""=> map.Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");"""),
                                                                              RegisteredAndRenamed)
                                                                        .AfterTheFixOf("Renamed"))
                                              .TheMapper())
                .Must().Be("""
                           using Compze.TypeIdentifiers;

                           [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]

                           namespace Consumer;

                           class TypeIds : IAssemblyTypeMapper
                           {
                              public void Map(IAssemblyTypeMappingRegistrar map) => map.Map<Registered>("<GUID>")
                                                                                       .Map<Renamed>("<GUID>");
                           }
                           """);

   [XF] public async Task adds_a_statement_to_a_mapper_that_maps_nothing_yet() =>
      LinesAdded.WithEachGuidAsAPlaceholder(await (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("""
                                                                                                                {
                                                                                                                   }
                                                                                                                """),
                                                                              "namespace Consumer; public class Registered;")
                                                                        .AfterTheFixOf("Registered"))
                                              .TheMapper())
                .Must().Be("""
                           using Compze.TypeIdentifiers;

                           [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]

                           namespace Consumer;

                           class TypeIds : IAssemblyTypeMapper
                           {
                              public void Map(IAssemblyTypeMappingRegistrar map) {
                                 map.Map<Registered>("<GUID>");
                              }
                           }
                           """);

   [XF] public async Task leaves_an_assembly_that_compiles_with_no_warning_of_a_type_id() =>
      (await (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""), RegisteredAndRenamed)
                                   .AfterTheFixOf("Renamed"))
         .Warnings())
     .Must().BeEmpty();

   [XF] public async Task writes_a_new_GUID_each_time_it_is_applied() =>
      new[] { await TheGuidItWritesForRenamed(), await TheGuidItWritesForRenamed() }.Must().Satisfy(it => it[0] != it[1]);

   static async Task<string> TheGuidItWritesForRenamed() =>
      LinesAdded.TheGuidsIn(await (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""), RegisteredAndRenamed)
                                                        .AfterTheFixOf("Renamed"))
                              .TheMapper())
                .Single(it => it != "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11");

   public class applied_to_every_warning_at_once
   {
      const string TheMapper = """
                               using Compze.TypeIdentifiers;

                               [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]

                               namespace Consumer;

                               class TypeIds : IAssemblyTypeMapper
                               {
                                  public void Map(IAssemblyTypeMappingRegistrar map) => map
                                     .Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")
                                     .Map<Renamed>("2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22");
                               }
                               """;

      const string TheTypes = """
                              namespace Consumer;

                              public class Registered;
                              public class Renamed;
                              public interface IUserTevent;
                              public abstract class UserTevent : IUserTevent;
                              public enum Role { Reader, Writer }
                              public class Page<TItem> { public class Line; }
                              """;

      readonly Task<ConsumerProject> _fixed = ConsumerProject.With(TheMapper, TheTypes).AfterFixingEveryWarning();

      [XF] public async Task each_type_it_warned_of_is_mapped_to_a_GUID_of_its_own_on_a_line_of_its_own_and_every_line_of_the_mapper_is_kept() =>
         LinesAdded.To(TheMapper, await (await _fixed).TheMapper())
                  ?.Select(LinesAdded.WithEachGuidAsAPlaceholder)
                   .Must().SequenceEqual([
                                            "      .Map<IUserTevent>(\"<GUID>\")\n",
                                            "      .MapOpenGeneric(typeof(Page<>), \"<GUID>\")\n",
                                            "      .MapOpenGeneric(typeof(Page<>.Line), \"<GUID>\")\n",
                                            "      .Map<Role>(\"<GUID>\")\n",
                                            "      .Map<UserTevent>(\"<GUID>\")\n"
                                         ]);

      [XF] public async Task the_GUIDs_differ() =>
         LinesAdded.TheGuidsIn(await (await _fixed).TheMapper()).Must().Satisfy(it => it.Count == 7 && it.Distinct().Count() == 7);

      [XF] public async Task the_assembly_compiles_with_no_warning_of_a_type_id() =>
         new { Errors = await (await _fixed).Errors(), Warnings = await (await _fixed).Warnings() }
           .Must().Satisfy(it => it.Errors.Count == 0 && it.Warnings.Count == 0);

      [XF] public async Task a_type_map_built_from_the_assembly_gives_a_type_id_to_each_type_it_warned_of_and_to_an_array_and_a_constructed_type_of_them() =>
         TheTypesItWarnedOfWithNoTypeIdIn(await (await _fixed).Loaded()).Must().BeEmpty();

      /// <summary>
      /// The types it warned of, and an array and a constructed type of them, that a type map built from <paramref name="assembly"/> gives no<br/>
      /// type id. <paramref name="assembly"/> is loaded into a load context of its own, as a plugin's is, and asked of from the default one.
      /// </summary>
      static IReadOnlyList<string> TheTypesItWarnedOfWithNoTypeIdIn(Assembly assembly)
      {
         var typeMap = new TypeMapBuilder().MapTypesFromAssembly(assembly).Build();
         return [.. TheTypesItWarnedOfIn(assembly).Where(it => !typeMap.TryGetId(it, out _)).Select(it => it.ToString())];
      }

      static IEnumerable<Type> TheTypesItWarnedOfIn(Assembly assembly) =>
      [
         assembly.GetType("Consumer.IUserTevent")!,
         assembly.GetType("Consumer.IUserTevent")!.MakeArrayType(),
         assembly.GetType("Consumer.UserTevent")!,
         assembly.GetType("Consumer.Role")!,
         assembly.GetType("Consumer.Page`1")!.MakeGenericType(typeof(int)),
         assembly.GetType("Consumer.Page`1+Line")!.MakeGenericType(typeof(int))
      ];
   }
}
