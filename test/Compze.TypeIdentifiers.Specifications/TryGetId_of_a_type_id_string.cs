using System.Reflection;
using System.Runtime.Loader;
using Compze.Must;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable CA1052

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// <see cref="ITypeMap.TryGetId(string,out TypeId)"/> resolves a type-id string as <see cref="ITypeMap.GetId(string)"/> does,
/// and returns false, without throwing, where the string names a type the map can't resolve.
/// </summary>
public class TryGetId_of_a_type_id_string
{
   const string AGuidNothingIsMappedTo = "5f0c2b7e-8d41-4a39-b6e2-91c4d7a03f58";
   readonly ITypeMap _typeMap = new TypeMapBuilder().MapTypesFromAssembly(typeof(RegistrationTestEntity).Assembly).Build();

   public class that_names_a_mapped_type : TryGetId_of_a_type_id_string
   {
      readonly bool _returned;
      readonly TypeId? _id;
      public that_names_a_mapped_type() => _returned = _typeMap.TryGetId(_typeMap.GetId(typeof(RegistrationTestGeneric<RegistrationTestEntity>)).CanonicalString, out _id);

      [XF] public void returns_true() => _returned.Must().BeTrue();
      [XF] public void the_out_parameter_is_the_id_of_that_type() => _id!.Type.Must().Be(typeof(RegistrationTestGeneric<RegistrationTestEntity>));
   }

   public class with_a_guid_the_map_has_no_mapping_for : TryGetId_of_a_type_id_string
   {
      readonly bool _returned;
      readonly TypeId? _id;
      public with_a_guid_the_map_has_no_mapping_for() => _returned = _typeMap.TryGetId($"{AGuidNothingIsMappedTo}, 0", out _id);

      [XF] public void returns_false() => _returned.Must().BeFalse();
      [XF] public void leaves_the_out_parameter_null() => _id.Must().BeNull();
   }

   public class of_a_mapped_generic_type_whose_type_argument_has_a_guid_the_map_has_no_mapping_for : TryGetId_of_a_type_id_string
   {
      readonly bool _returned;

      public of_a_mapped_generic_type_whose_type_argument_has_a_guid_the_map_has_no_mapping_for()
      {
         var mappedArgumentsGuid = _typeMap.GetId(typeof(RegistrationTestEntity)).CanonicalString.Split(',')[0];
         var typeIdString = _typeMap.GetId(typeof(RegistrationTestGeneric<RegistrationTestEntity>)).CanonicalString.Replace(mappedArgumentsGuid, AGuidNothingIsMappedTo, StringComparison.Ordinal);
         _returned = _typeMap.TryGetId(typeIdString, out _);
      }

      [XF] public void returns_false() => _returned.Must().BeFalse();
   }

   public class naming_a_type_in_an_assembly_that_is_not_loaded : TryGetId_of_a_type_id_string
   {
      readonly bool _returned;
      public naming_a_type_in_an_assembly_that_is_not_loaded() => _returned = _typeMap.TryGetId("Some.Namespace.SomeType, An.Assembly.That.Does.Not.Exist", out _);

      [XF] public void returns_false() => _returned.Must().BeFalse();
   }

   public class that_is_not_a_type_id_string_at_all : TryGetId_of_a_type_id_string
   {
      [XF] public void throws_a_FormatException() => Invoking(() => _typeMap.TryGetId("not a type id string", out _)).Must().Throw<FormatException>();
   }

   [XF] public void a_missing_nested_type_of_a_forwarded_type_returns_false() =>
      _typeMap.TryGetId("System.Environment+RemovedNestedType, System.Runtime", out _).Must().BeFalse();

   public class in_an_assembly_with_a_missing_dependency : TryGetId_of_a_type_id_string
   {
      readonly ITypeMap _stableMap = new TypeMapBuilder().UseStableNameStrategyForAssemblyContaining<EndToEndTestMappings>().Build();

      [XF] public void a_type_that_needs_the_dependency_reports_the_load_failure() =>
         WithTheTypeMappingInterfaceMissing(() =>
            Invoking(() => _stableMap.TryGetId(typeof(EndToEndTestMappings).AssemblyQualifiedName!, out _))
              .Must().Throw<FileNotFoundException>());

      [XF] public void a_nested_generic_type_that_needs_the_dependency_reports_the_load_failure() =>
         WithTheTypeMappingInterfaceMissing(() =>
            Invoking(() => _stableMap.TryGetId(typeof(INestedTypeRequiringTheInterface<int>).AssemblyQualifiedName!, out _))
              .Must().Throw<FileNotFoundException>());

      [XF] public void a_type_absent_from_that_assembly_returns_false() =>
         WithTheTypeMappingInterfaceMissing(() =>
            _stableMap.TryGetId($"Removed.Type, {typeof(EndToEndTestMappings).Assembly.GetName().Name}", out _).Must().BeFalse());

      interface INestedTypeRequiringTheInterface<out T> : IAssemblyTypeMapper, IEnumerable<T>;

      static void WithTheTypeMappingInterfaceMissing(Action check)
      {
         var deployment = new WithoutTheTypeMappingInterface();
         try
         {
            deployment.LoadFromAssemblyPath(typeof(EndToEndTestMappings).Assembly.Location);
            using(deployment.EnterContextualReflection()) check();
         }
         finally
         {
            deployment.Unload();
         }
      }

      sealed class WithoutTheTypeMappingInterface() : AssemblyLoadContext(isCollectible: true)
      {
         protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name == typeof(IAssemblyTypeMapper).Assembly.GetName().Name ? throw new FileNotFoundException(assemblyName.FullName) : null;
      }
   }
}
