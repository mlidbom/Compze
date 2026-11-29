using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The <see cref="JsonSerializerOptions"/> every one of Compze's System.Text.Json serializers writes and reads a consumer's types<br/>
/// with: indented, with non-ASCII text as it is, polymorphism through the type map, and domain types as they are.</summary>
static class CompzesJsonSerializerOptions
{
   ///<summary>The options for <paramref name="typeMap"/>'s types, with <paramref name="rulesOfTheSerializer"/> applied to each contract after<br/>
   /// the rules every serializer has.</summary>
   internal static JsonSerializerOptions For(ITypeMap typeMap, params Action<JsonTypeInfo>[] rulesOfTheSerializer)
   {
      var resolver = new DefaultJsonTypeInfoResolver
                     {
                        Modifiers =
                        {
                           DomainTypesAsTheyAre.Modify,
                           HonourIgnoreDataMember.Modify,
                           new PolymorphismThroughTheTypeMap(typeMap).Modify
                        }
                     };
      foreach(var rule in rulesOfTheSerializer) resolver.Modifiers.Add(rule);

      var options = new JsonSerializerOptions
                    {
                       WriteIndented = true,
                       IncludeFields = true,
                       NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
                       Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                       TypeInfoResolver = resolver,
                       //An id type of the consumer's own carries no converter of its own, since System.Text.Json reads one only off the type itself.
                       Converters = { new EntityIdJsonConverter() }
                    };
      options.MakeReadOnly();
      return options;
   }
}
