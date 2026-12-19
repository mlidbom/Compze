using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// What a type map lists in advance, for a serializer that must know beforehand every type a value may have: the types mapped to a<br/>
/// GUID of their own, the types of the assemblies declared stable-named, and the generic type definitions whose constructed types it<br/>
/// can't list; and which types' ids are their .NET names.
/// </summary>
/// <remarks>The assembly of <see cref="ContainerOptions"/> declares no mappings of its own, so it is the one declared stable-named.</remarks>
public class What_a_type_map_lists
{
   readonly ITypeMap _map = new TypeMapBuilder().MapTypesFromAssemblyContaining<RegistrationTestEntity>()
                                                .UseStableNameStrategyForAssemblyContaining<ContainerOptions>()
                                                .Build();

   [XF] public void the_types_mapped_to_a_guid_of_their_own_hold_a_type_its_assembly_mapped() =>
      _map.TypesMappedToAGuidOfTheirOwn.Must().Contain(typeof(RegistrationTestEntity));

   [XF] public void they_hold_no_type_constructed_from_a_generic_type_definition_it_mapped() =>
      _map.TypesMappedToAGuidOfTheirOwn.Contains(typeof(RegistrationTestGeneric<RegistrationTestEntity>)).Must().BeFalse();

   [XF] public void the_open_generic_types_mapped_to_a_guid_of_their_own_hold_the_generic_type_definition_it_mapped() =>
      _map.OpenGenericTypesMappedToAGuidOfTheirOwn.Must().Contain(typeof(RegistrationTestGeneric<>));

   [XF] public void the_types_of_the_assemblies_declared_stable_named_hold_a_type_of_that_assembly() =>
      _map.TypesOfTheAssembliesDeclaredStableNamed.Must().Contain(typeof(ContainerOptions));

   [XF] public void they_hold_no_type_of_the_framework() =>
      _map.TypesOfTheAssembliesDeclaredStableNamed.Contains(typeof(string)).Must().BeFalse();

   [XF] public void it_keeps_the_name_of_a_type_of_the_framework() => _map.KeepsTheNameOf(typeof(string)).Must().BeTrue();

   [XF] public void it_keeps_the_name_of_a_type_of_an_assembly_declared_stable_named() => _map.KeepsTheNameOf(typeof(ContainerOptions)).Must().BeTrue();

   [XF] public void it_keeps_no_name_of_a_type_mapped_to_a_guid() => _map.KeepsTheNameOf(typeof(RegistrationTestEntity)).Must().BeFalse();
}
