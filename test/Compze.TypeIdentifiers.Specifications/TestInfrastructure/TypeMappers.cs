using Compze.Tests.Infrastructure.ConsumerProjects;

namespace Compze.TypeIdentifiers.Specifications.TestInfrastructure;

/// <summary>The files of type mappers that a consumer writes, for <see cref="ConsumerProject"/>, each in the namespace <c>Consumer</c>.</summary>
static class TypeMappers
{
   /// <summary>
   /// A type mapper, <c>TypeIds</c>, that says it maps every type of its assembly that can be a value, and maps with each of<br/>
   /// <paramref name="calls"/>, such as <c>.Map&lt;Registered&gt;("…")</c>, one after the other, each on a line of its own.
   /// </summary>
   internal static string MappingEveryTypeThatCanBeAValueWith(params string[] calls) =>
      $$"""
        using Compze.TypeIdentifiers;

        [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds), MapsEveryTypeThatCanBeAValue = true)]

        namespace Consumer;

        class TypeIds : IAssemblyTypeMapper
        {
           public void Map(IAssemblyTypeMappingRegistrar map) => map
              {{string.Join("\n      ", calls)}};
        }
        """;

   /// <summary>
   /// A type mapper, <c>TypeIds</c>, whose <c>Map</c> method's parameter is <c>map</c> and whose body is <paramref name="mapMethodsBody"/>,<br/>
   /// a block or an expression body, from its opening brace or its arrow; with <paramref name="sayingItMapsEveryTypeThatCanBeAValue"/> in<br/>
   /// its <c>AssemblyTypeMapper</c> attribute.
   /// </summary>
   internal static string WithTheMapMethodsBody(string mapMethodsBody, string sayingItMapsEveryTypeThatCanBeAValue = ", MapsEveryTypeThatCanBeAValue = true") =>
      $$"""
        using Compze.TypeIdentifiers;

        [assembly: AssemblyTypeMapper(typeof(Consumer.TypeIds){{sayingItMapsEveryTypeThatCanBeAValue}})]

        namespace Consumer;

        class TypeIds : IAssemblyTypeMapper
        {
           public void Map(IAssemblyTypeMappingRegistrar map) {{mapMethodsBody}}
        }
        """;
}
