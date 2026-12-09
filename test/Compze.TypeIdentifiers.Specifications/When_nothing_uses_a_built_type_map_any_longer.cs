using System.Runtime.CompilerServices;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// The maps <see cref="TypeMapBuilder.Build"/> shares among equal declarations are held weakly: a map nothing uses any
/// longer is collected, and lets go of the types it maps, so that an assembly loaded to be unloaded again, such as a
/// plugin's, can be.
/// </summary>
[Collection(nameof(SpecificationsOfWhatTheGarbageCollectorCollects))]
public class When_nothing_uses_a_built_type_map_any_longer
{
   readonly WeakReference _map;

   public When_nothing_uses_a_built_type_map_any_longer()
   {
      _map = AMapThatGaveAnIdAndIsUsedNoLonger();
      GC.Collect();
      GC.WaitForPendingFinalizers();
      GC.Collect();
   }

   [XF] public void it_is_collected() => _map.IsAlive.Must().BeFalse();

   /// <summary>A method of its own, so that nothing of it is left on the stack of the caller, which checks what was collected.</summary>
   [MethodImpl(MethodImplOptions.NoInlining)]
   static WeakReference AMapThatGaveAnIdAndIsUsedNoLonger()
   {
      var map = new TypeMapBuilder().MapTypesFromAssemblyContaining<RegistrationTestEntity>().Build();
      map.GetId(typeof(RegistrationTestEntity));
      return new WeakReference(map);
   }
}
