using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// <see cref="TypeMapBuilder.Build"/> gives one map for equal declarations, so that what is built for a map, such as a
/// serializer's options, is built once for every container that declares the same. Declarations that differ give maps
/// of their own, each answering by its own declarations alone.
/// </summary>
public class When_two_builders_build_type_maps
{
   static TypeMapBuilder MappingTheTestTypes() => new TypeMapBuilder().MapTypesFromAssemblyContaining<RegistrationTestEntity>();

   public class from_the_same_declarations : When_two_builders_build_type_maps
   {
      readonly ITypeMap _first = MappingTheTestTypes().Build();
      readonly ITypeMap _second = MappingTheTestTypes().Build();

      [XF] public void they_build_one_map() => ReferenceEquals(_first, _second).Must().BeTrue();
   }

   /// <summary>The assembly of <see cref="ContainerOptions"/> declares no mappings of its own, so declaring it stable-named is how a<br/>
   /// map gets ids for its types.</summary>
   public class where_the_first_also_declares_an_assembly_stable_named : When_two_builders_build_type_maps
   {
      readonly ITypeMap _first = MappingTheTestTypes().UseStableNameStrategyForAssemblyContaining<ContainerOptions>().Build();
      readonly ITypeMap _second = MappingTheTestTypes().Build();

      [XF] public void they_build_two_maps() => ReferenceEquals(_first, _second).Must().BeFalse();
      [XF] public void the_first_has_an_id_for_a_type_of_that_assembly() => _first.TryGetId(typeof(ContainerOptions), out _).Must().BeTrue();
      [XF] public void the_second_has_none() => _second.TryGetId(typeof(ContainerOptions), out _).Must().BeFalse();
   }

   public class where_the_second_also_declares_an_assembly_stable_named : When_two_builders_build_type_maps
   {
      readonly ITypeMap _first = MappingTheTestTypes().Build();
      readonly ITypeMap _second = MappingTheTestTypes().UseStableNameStrategyForAssemblyContaining<ContainerOptions>().Build();

      [XF] public void they_build_two_maps() => ReferenceEquals(_first, _second).Must().BeFalse();
      [XF] public void the_first_has_no_id_for_a_type_of_that_assembly() => _first.TryGetId(typeof(ContainerOptions), out _).Must().BeFalse();
      [XF] public void the_second_has_one() => _second.TryGetId(typeof(ContainerOptions), out _).Must().BeTrue();
   }

   public class where_only_the_first_maps_an_assemblys_types : When_two_builders_build_type_maps
   {
      readonly ITypeMap _first = MappingTheTestTypes().Build();
      readonly ITypeMap _second = new TypeMapBuilder().Build();

      [XF] public void they_build_two_maps() => ReferenceEquals(_first, _second).Must().BeFalse();
      [XF] public void the_second_has_no_id_for_a_type_the_first_maps() => _second.TryGetId(typeof(RegistrationTestEntity), out _).Must().BeFalse();
   }
}
