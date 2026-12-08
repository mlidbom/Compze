using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The <see cref="JsonSerializerOptions"/> every one of Compze's System.Text.Json serializers writes and reads a consumer's types<br/>
/// with: indented, text escaped only where JSON requires it and at line breaks, polymorphism through the type map, and domain types as they are.</summary>
static class CompzesJsonSerializerOptions
{
   ///<summary>Whether <see cref="For"/> hands every container whose type map has the same mappings the same options, rather than options of<br/>
   /// its own, so that System.Text.Json builds each type's contract once in the process rather than once in each container.</summary>
   internal static bool SharedAcrossContainers { get; set; }

   static readonly ConcurrentDictionary<WhatTheOptionsAreMadeFrom, JsonSerializerOptions> Shared = new();

   static long _optionsBuilt;
   static long _contractsBuilt;

   ///<summary>How many options this process has built, and how many contracts System.Text.Json has built in them.</summary>
   internal static (long Options, long Contracts) WhatThisProcessBuilt() => (Interlocked.Read(ref _optionsBuilt), Interlocked.Read(ref _contractsBuilt));

   static CompzesJsonSerializerOptions()
   {
      //wip: counts for the measurement of topic 80da3fb7aa8b443ea4a29b7959739702: each process writes what it built to the folder named.
      var countsFolder = Environment.GetEnvironmentVariable("COMPOSABLE_SERIALIZER_OPTIONS_COUNTS_FOLDER");
      if(countsFolder != null)
         AppDomain.CurrentDomain.ProcessExit += (_, _) => File.WriteAllText(Path.Combine(countsFolder, $"{Environment.ProcessId}.txt"),
                                                                            $"{Interlocked.Read(ref _optionsBuilt)} {Interlocked.Read(ref _contractsBuilt)} {AppContext.BaseDirectory}");
   }

   ///<summary>The options for <paramref name="typeMap"/>'s types, with <paramref name="rulesOfTheSerializer"/> applied to each contract among<br/>
   /// the rules every serializer has: after those that leave properties out, before those that bind what is left.</summary>
   internal static JsonSerializerOptions For(ITypeMap typeMap, params Action<JsonTypeInfo>[] rulesOfTheSerializer)
   {
      //wip: a prototype for measuring what sharing the options across containers saves (topic 80da3fb7aa8b443ea4a29b7959739702). Its key
      //   leaves out the type map's GUIDs, retired GUIDs and stable-named assemblies. A design built for keeps would have TypeMapBuilder hand
      //   back one map for equal declarations, and key the options by that map.
      if(!SharedAcrossContainers) return Built(typeMap, rulesOfTheSerializer);
      return Shared.GetOrAdd(new WhatTheOptionsAreMadeFrom(typeMap, rulesOfTheSerializer), static it => Built(it.TypeMap, it.RulesOfTheSerializer));
   }

   ///<summary>Empties the options <see cref="SharedAcrossContainers"/> keeps, so that the next container builds them again.</summary>
   internal static void ForgetTheSharedOptions() => Shared.Clear();

   static JsonSerializerOptions Built(ITypeMap typeMap, Action<JsonTypeInfo>[] rulesOfTheSerializer)
   {
      Interlocked.Increment(ref _optionsBuilt);
      var resolver = new DefaultJsonTypeInfoResolver
                     {
                        Modifiers =
                        {
                           _ => Interlocked.Increment(ref _contractsBuilt),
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
