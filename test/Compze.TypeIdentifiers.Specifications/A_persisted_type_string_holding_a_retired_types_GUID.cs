using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052 //I should make an inherited class static? Really?

namespace Compze.TypeIdentifiers.Specifications;

///<summary>A type mapped with <see cref="IAssemblyTypeMappingRegistrar.ReadRetiredTypeAs{T}"/>: <see cref="EndToEndTestMappings"/> has the<br/>
/// <see cref="EndToEndTestMappings.RetiredTypeId"/> read as a <see cref="RegistrationTestEntity"/>.</summary>
public class A_persisted_type_string_holding_a_retired_types_GUID
{
   readonly ITypeMap _typeMap = new TypeMapBuilder().MapTypesFromAssembly(typeof(EndToEndTestMappings).Assembly).Build();

   static string WithTheRetiredTypesGuid(string persistedTypeString) =>
      persistedTypeString.Replace(EndToEndTestMappings.RegistrationTestEntityId, EndToEndTestMappings.RetiredTypeId, StringComparison.Ordinal);

   public class on_its_own : A_persisted_type_string_holding_a_retired_types_GUID
   {
      readonly TypeId _resolved;

      public on_its_own() => _resolved = _typeMap.GetId(WithTheRetiredTypesGuid(_typeMap.GetId(typeof(RegistrationTestEntity)).CanonicalString));

      [XF] public void resolves_to_the_type_it_is_read_as() => _resolved.Type.Must().Be(typeof(RegistrationTestEntity));

      [XF] public void resolves_to_the_persisted_string_of_that_type_s_own_mapping() =>
         _resolved.CanonicalString.Must().Be(_typeMap.GetId(typeof(RegistrationTestEntity)).CanonicalString);
   }

   public class as_a_generic_argument : A_persisted_type_string_holding_a_retired_types_GUID
   {
      readonly TypeId _resolved;

      public as_a_generic_argument() => _resolved = _typeMap.GetId(WithTheRetiredTypesGuid(_typeMap.GetId(typeof(List<RegistrationTestEntity>)).CanonicalString));

      [XF] public void resolves_to_the_generic_type_constructed_over_the_type_it_is_read_as() => _resolved.Type.Must().Be(typeof(List<RegistrationTestEntity>));
   }

   public class the_type_it_is_read_as : A_persisted_type_string_holding_a_retired_types_GUID
   {
      [XF] public void is_written_with_the_GUID_of_its_own_mapping() =>
         _typeMap.GetId(typeof(RegistrationTestEntity)).CanonicalString.Must().Satisfy(it => it.Contains(EndToEndTestMappings.RegistrationTestEntityId, StringComparison.Ordinal)
                                                                                            && !it.Contains(EndToEndTestMappings.RetiredTypeId, StringComparison.Ordinal));
   }
}
