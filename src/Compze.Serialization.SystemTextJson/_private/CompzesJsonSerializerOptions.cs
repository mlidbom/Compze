using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The <see cref="JsonSerializerOptions"/> every one of Compze's System.Text.Json serializers writes and reads a consumer's types<br/>
/// with: indented, text escaped only where JSON requires it and at line breaks, polymorphism through the type map, and domain types as they are.</summary>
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
      resolver.Modifiers.Add(HonourRemovedMembers.Modify);
      resolver.Modifiers.Add(DeclaredUnions.RequireUnionMembers);
      resolver.Modifiers.Add(ExtensionDataOfObjectsHoldsTheStoredJson.Modify);
      resolver.Modifiers.Add(RefuseMembersTheTypeDoesntHave.Modify);
      var types = new TypesTheTypeMapLists(typeMap);
      var polymorphismOfInterfacesAndAbstractClasses = new PolymorphismOfInterfacesAndAbstractClasses(typeMap, types);
      resolver.Modifiers.Add(new PolymorphismThroughTheTypeMap(types).Modify);
      resolver.Modifiers.Add(polymorphismOfInterfacesAndAbstractClasses.ReadPastTheTypeIdItWrites);
      resolver.Modifiers.Add(new RefuseValuesOfDerivedTypesWrittenAsTheirBase(typeMap).Modify);

      var options = new JsonSerializerOptions
                    {
                       WriteIndented = true,
                       IncludeFields = true,
                       NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
                       Encoder = EscapingOnlyWhatJsonRequiresAndLineBreaks.Instance,
                       TypeInfoResolver = resolver,
                       Converters = { new DeclaredUnions(typeMap), new StoreOnlyScalarsAsJsonValue(), new WriteTypeConvertedValuesAsText(), polymorphismOfInterfacesAndAbstractClasses }
                    };
      options.MakeReadOnly();
      return options;
   }
}
