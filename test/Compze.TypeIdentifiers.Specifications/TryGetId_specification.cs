using Compze.Must;

using Compze.xUnitBDD;
using Xunit;

#pragma warning disable CA1052

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// <see cref="ITypeMap.TryGetId"/> returns the canonical id for any type it can currently map, and false —
/// without throwing — for a type that is neither mapped nor from a stable assembly.
/// </summary>
public class TryGetId_specification
{
   static ITypeMap BuildMapper() => new TypeMapBuilder().MapTypesFromAssembly(typeof(RegistrationTestEntity).Assembly).Build();

   public class For_a_mapped_type : TryGetId_specification
   {
      [XF] public void returns_true() =>
         BuildMapper().TryGetId(typeof(RegistrationTestEntity), out _).Must().Be(true);

      [XF] public void out_parameter_is_the_canonical_id()
      {
         BuildMapper().TryGetId(typeof(RegistrationTestEntity), out var id);
         id!.CanonicalString.Must().Be($"{EndToEndTestMappings.RegistrationTestEntityId}, 0");
      }
   }

   public class For_a_stable_runtime_type : TryGetId_specification
   {
      [XF] public void returns_true() =>
         BuildMapper().TryGetId(typeof(string), out _).Must().Be(true);
   }

   public class For_an_unmapped_non_stable_type : TryGetId_specification
   {
      [XF] public void returns_false() =>
         BuildMapper().TryGetId(typeof(TryGetId_specification), out _).Must().Be(false);

      [XF] public void leaves_the_out_parameter_null()
      {
         BuildMapper().TryGetId(typeof(TryGetId_specification), out var id);
         Assert.Null(id);
      }
   }

   [XF] public void both_overloads_find_the_same_id_as_GetId_for_a_constructed_stable_generic()
   {
      var map = BuildMapper();
      var id = map.GetId(typeof(List<int>));
      map.TryGetId(typeof(List<int>), out var fromType).Must().BeTrue();
      fromType.Must().Be(id);
      map.TryGetId(id.CanonicalString, out var fromText).Must().BeTrue();
      fromText.Must().Be(id);
   }

   [XF] public void an_unmapped_open_generic_and_its_construction_still_have_no_identity()
   {
      var map = BuildMapper();
      map.TryGetId(typeof(IUnmapped<>), out _).Must().BeFalse();
      map.TryGetId(typeof(IUnmapped<int>), out _).Must().BeFalse();
      map.TryGetId(typeof(List<IUnmapped<int>>), out _).Must().BeFalse();
   }

   interface IUnmapped<T>;
}
