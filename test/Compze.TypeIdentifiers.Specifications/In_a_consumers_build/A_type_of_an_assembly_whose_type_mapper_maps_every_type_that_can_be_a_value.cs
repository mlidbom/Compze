using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.TypeIdentifiers.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.TypeIdentifiers.Specifications.In_a_consumers_build;

public class A_type_of_an_assembly_whose_type_mapper_maps_every_type_that_can_be_a_value
{
   [XF] public async Task that_the_mapper_maps_gets_no_warning() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Registered;")
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task that_the_mapper_does_not_map_gets_CompzeTypeIdentifiers0001_at_its_name() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Registered; public class Renamed;")
                            .Warnings())
     .Must().SequenceEqual(["CompzeTypeIdentifiers0001 at Renamed"]);

   [XF] public async Task that_is_an_interface_an_abstract_class_a_struct_an_enum_a_record_or_nested_in_another_type_and_unmapped_gets_CompzeTypeIdentifiers0001_at_each() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Outer>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  """
                                  namespace Consumer;

                                  public interface IAnInterface;
                                  public abstract class AnAbstractClass;
                                  public struct AStruct;
                                  public enum AnEnum { One }
                                  public record ARecord(string Name);
                                  public class Outer { internal class Nested; }
                                  """)
                            .Warnings())
     .Must().SequenceEqual([
                              "CompzeTypeIdentifiers0001 at IAnInterface",
                              "CompzeTypeIdentifiers0001 at AnAbstractClass",
                              "CompzeTypeIdentifiers0001 at AStruct",
                              "CompzeTypeIdentifiers0001 at AnEnum",
                              "CompzeTypeIdentifiers0001 at ARecord",
                              "CompzeTypeIdentifiers0001 at Nested"
                           ]);

   [XF] public async Task that_is_generic_and_mapped_with_MapOpenGeneric_gets_no_warning() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".MapOpenGeneric(typeof(Page<>), "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Page<TItem>;")
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task that_is_generic_and_mapped_only_as_a_constructed_type_gets_CompzeTypeIdentifiers0001_at_its_name() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Page<string>>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Page<TItem>;")
                            .Warnings())
     .Must().SequenceEqual(["CompzeTypeIdentifiers0001 at Page"]);

   [XF] public async Task that_is_nested_in_a_generic_type_and_mapped_with_MapOpenGeneric_gets_no_warning() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".MapOpenGeneric(typeof(Page<>), "9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")""",
                                                                                  """.MapOpenGeneric(typeof(Page<>.Line), "2c0e7d55-61f4-4a0b-9a4e-8b3f1d7c6e22")"""),
                                  "namespace Consumer; public class Page<TItem> { public class Line; }")
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task that_can_never_be_a_value_gets_no_warning() =>
      (await ConsumerProject.With(TypeMappers.WithTheMapMethodsBody("{ }"),
                                  """
                                  using System;
                                  using System.Text.Json;
                                  using System.Text.Json.Serialization;

                                  namespace Consumer;

                                  public static class AStaticClass;
                                  public delegate void ADelegate();
                                  public ref struct ARefStruct;
                                  public sealed class AnAttribute : Attribute;
                                  public sealed class AJsonConverter : JsonConverter<string>
                                  {
                                     public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => "";
                                     public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) {}
                                  }
                                  file class AFileLocalClass;
                                  """)
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task declared_only_in_code_a_source_generator_made_gets_no_warning() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Registered;",
                                  generated: "// <auto-generated/>\nnamespace Consumer; public class MadeByAGenerator;")
                            .Warnings())
     .Must().BeEmpty();

   [XF] public async Task that_the_mapper_does_not_map_gets_a_warning_that_says_why_it_needs_a_type_id_and_how_to_map_it() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Registered>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Registered; public class Page<TItem>;")
                            .WarningMessages())
     .Must().SequenceEqual([
                              "'Page<TItem>' can be a value, and 'TypeIds', its assembly's type mapper, says it maps every type of the assembly that can be a value, but gives 'Page<TItem>' no type id. "
                            + "Compze writes a value with the type id of its type wherever the type it is declared as isn't the type it is, such as a value held behind an interface, or an item of a list held as an IReadOnlyList<T>: "
                            + "a value of 'Page<TItem>' fails there, when it is first written. "
                            + "Map it in 'TypeIds': map.MapOpenGeneric(typeof(Page<>), \"<a new GUID>\"). The code fix does, with a new GUID."
                           ]);

   [XF] public async Task that_the_mapper_cannot_name_gets_a_warning_that_says_to_make_it_accessible_to_the_mapper() =>
      (await ConsumerProject.With(TypeMappers.MappingEveryTypeThatCanBeAValueWith(""".Map<Outer>("9a1f0c4e-3b55-4b8e-a5e1-0d2c7f6b8a11")"""),
                                  "namespace Consumer; public class Outer { class Hidden; }")
                            .WarningMessages())
     .Must().Satisfy(it => it.Count == 1 && it[0].EndsWith("'TypeIds' can't name it: make it accessible there, and map it: map.Map<Outer.Hidden>(\"<a new GUID>\").", StringComparison.Ordinal));
}
