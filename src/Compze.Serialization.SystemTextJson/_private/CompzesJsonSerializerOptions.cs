using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The <see cref="JsonSerializerOptions"/> every one of Compze's System.Text.Json serializers writes and reads a consumer's types<br/>
/// with: indented, text escaped only where JSON requires it and at line breaks, polymorphism through the type map, and domain types as they are.</summary>
///<remarks>System.Text.Json builds a type's contract once in each options instance, and Compze's serializer compiles the setters of its<br/>
/// private members as it does: in a container that writes and reads a few values, most of the time its serializers take. So the options<br/>
/// are built once for each type map and set of rules, and every serializer of every container with that type map shares them.<br/>
/// <see cref="TypeMapBuilder.Build"/> gives one type map for equal declarations, so containers that declare the same share their options.</remarks>
///<remarks>The options are kept for as long as their type map is: a type map nothing uses any longer is collected, with its options and the<br/>
/// contracts built in them, so that an assembly loaded to be unloaded again, such as a plugin's, can be.</remarks>
static class CompzesJsonSerializerOptions
{
   static readonly ConditionalWeakTable<ITypeMap, IThreadShared<List<OptionsWithTheirRules>>> BuiltForEachTypeMap = new();

   ///<summary>The options for <paramref name="typeMap"/>'s types, with <paramref name="rulesOfTheSerializer"/> applied to each contract among<br/>
   /// the rules every serializer has: after those that leave properties out, before those that bind what is left.</summary>
   ///<remarks>Built once for each type map and sequence of rules: a rule is the same as another when it is the same method of the same object.</remarks>
   internal static JsonSerializerOptions For(ITypeMap typeMap, params Action<JsonTypeInfo>[] rulesOfTheSerializer) =>
      WithRules(typeMap, [..rulesOfTheSerializer, BindMembers, RefuseMembersTheTypeDoesntHave.Modify]);

   internal static JsonSerializerOptions SkippingUnknownMembers(ITypeMap typeMap) => WithRules(typeMap, [BindMembers]);

   static void BindMembers(JsonTypeInfo typeInfo)
   {
      DefaultsForConstructorParametersNoPropertyHolds.Modify(typeInfo);
      HonourRemovedMembers.Modify(typeInfo);
      DeclaredUnions.RequireUnionMembers(typeInfo);
      ExtensionDataOfObjectsHoldsTheStoredJson.Modify(typeInfo);
   }

   static JsonSerializerOptions WithRules(ITypeMap typeMap, Action<JsonTypeInfo>[] rulesOfTheSerializer) =>
      BuiltForEachTypeMap.GetOrAdd(typeMap, _ => IThreadShared.New(new List<OptionsWithTheirRules>()))
                         .Locked(built =>
                          {
                             if(built.FirstOrDefault(it => it.WereBuiltWith(rulesOfTheSerializer)) is {} alreadyBuilt) return alreadyBuilt.Options;

                             var options = New(typeMap, rulesOfTheSerializer);
                             built.Add(new OptionsWithTheirRules(options, rulesOfTheSerializer));
                             return options;
                          });

   static JsonSerializerOptions New(ITypeMap typeMap, Action<JsonTypeInfo>[] rulesOfTheSerializer)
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
      var types = new TypesTheTypeMapLists(typeMap);
      var polymorphismOfInterfacesAndAbstractClasses = new PolymorphismOfInterfacesAndAbstractClasses(typeMap, types);
      resolver.Modifiers.Add(new PolymorphismThroughTheTypeMap(types).Modify);
      resolver.Modifiers.Add(polymorphismOfInterfacesAndAbstractClasses.ReadPastTheTypeIdItWrites);
      resolver.Modifiers.Add(new RefuseValuesOfDerivedTypesWrittenAsTheirBase(typeMap).Modify);

      var options = new JsonSerializerOptions
                    {
                       WriteIndented = true,
                       NewLine = "\n", //Not the default, Environment.NewLine: stored JSON has the same bytes on every system.
                       IncludeFields = true,
                       NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
                       Encoder = EscapingOnlyWhatJsonRequiresAndLineBreaks.Instance,
                       TypeInfoResolver = resolver,
                       Converters = { new DeclaredUnions(typeMap), new StoreOnlyScalarsAsJsonValue(), new WriteTypeConvertedValuesAsText(), new CollectionsBuiltFromTheirItems(), polymorphismOfInterfacesAndAbstractClasses }
                    };
      options.MakeReadOnly();
      return options;
   }

   ///<summary>Options built for a type map, with the rules of the serializer they were built with.</summary>
   sealed class OptionsWithTheirRules
   {
      readonly Action<JsonTypeInfo>[] _rules;

      internal OptionsWithTheirRules(JsonSerializerOptions options, Action<JsonTypeInfo>[] rules)
      {
         Options = options;
         _rules = rules;
      }

      internal JsonSerializerOptions Options { get; }

      internal bool WereBuiltWith(Action<JsonTypeInfo>[] rules) => _rules.SequenceEqual(rules);
   }
}
