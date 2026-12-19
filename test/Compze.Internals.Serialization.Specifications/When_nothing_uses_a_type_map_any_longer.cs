using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;
using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization.Specifications;

///<summary>What the serializers build for a type map, such as their System.Text.Json options, is kept no longer than the type map is used:<br/>
/// once nothing uses it, the type map is collected, and lets go of the types it maps, so that an assembly loaded to be unloaded again, such<br/>
/// as a plugin's, can be.</summary>
[Collection(nameof(SpecificationsOfWhatTheGarbageCollectorCollects))]
public class When_nothing_uses_a_type_map_any_longer
{
   readonly WeakReference _typeMap;

   public When_nothing_uses_a_type_map_any_longer()
   {
      _typeMap = ATypeMapThatSerializersWithAndWithoutRulesOfTheirOwnWroteWith();
      GC.Collect();
      GC.WaitForPendingFinalizers();
      GC.Collect();
   }

   [XF] public void the_type_map_is_collected() => _typeMap.IsAlive.Must().BeFalse();

   ///<summary>A method of its own, so that nothing of it is left on the stack of the caller, which checks what was collected. Its type map<br/>
   /// is declared as no other specification's is, which could keep it alive: this assembly's types keep their .NET names.</summary>
   [MethodImpl(MethodImplOptions.NoInlining)]
   static WeakReference ATypeMapThatSerializersWithAndWithoutRulesOfTheirOwnWroteWith()
   {
      var typeMap = new TypeMapBuilder().UseStableNameStrategyForAssemblyContaining<When_nothing_uses_a_type_map_any_longer>().Build();
      var aParcelOfBooks = new When_two_type_maps_are_declared.HoldsAValue(new When_two_type_maps_are_declared.Parcel("books"));
      ICompzeSerializer.For(typeMap).Serialize(aParcelOfBooks);
      ICompzeSerializer.For(typeMap, ARuleThatChangesNothing).Serialize(aParcelOfBooks);
      return new WeakReference(typeMap);
   }

   static void ARuleThatChangesNothing(JsonTypeInfo typeInfo) {}
}
