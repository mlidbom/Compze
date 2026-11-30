using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The <see cref="JsonSerializerOptions"/> every one of Compze's System.Text.Json serializers writes and reads a consumer's types<br/>
/// with: indented, text escaped only as Newtonsoft escapes it, polymorphism through the type map, and domain types as they are.</summary>
static class CompzesJsonSerializerOptions
{
   ///<summary>The options for <paramref name="typeMap"/>'s types, with <paramref name="rulesOfTheSerializer"/> applied to each contract among<br/>
   /// the rules every serializer has: after those that leave properties out, before those that bind what is left.</summary>
   internal static JsonSerializerOptions For(ITypeMap typeMap, params Action<JsonTypeInfo>[] rulesOfTheSerializer)
   {
      var resolver = new DefaultJsonTypeInfoResolver
                     {
                        Modifiers =
                        {
                           DomainTypesAsTheyAre.Modify,
                           HonourIgnoreDataMember.Modify,
                           HonourSerializationCallbacks.Modify
                        }
                     };
      foreach(var rule in rulesOfTheSerializer) resolver.Modifiers.Add(rule);
      resolver.Modifiers.Add(DefaultsForConstructorParametersNoPropertyHolds.Modify);
      var types = new TypesTheTypeMapLists(typeMap);
      resolver.Modifiers.Add(new PolymorphismThroughTheTypeMap(types).Modify);

      var options = new JsonSerializerOptions
                    {
                       WriteIndented = true,
                       IncludeFields = true,
                       NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
                       Encoder = EscapingOnlyWhatNewtonsoftEscapes.Instance,
                       TypeInfoResolver = resolver,
                       Converters =
                       {
                          //An id type of the consumer's own carries no converter of its own, since System.Text.Json reads one only off the type itself.
                          new EntityIdJsonConverter(),
                          new PolymorphismOfInterfacesAndAbstractClasses(typeMap, types)
                       }
                    };
      options.MakeReadOnly();
      return options;
   }
}
