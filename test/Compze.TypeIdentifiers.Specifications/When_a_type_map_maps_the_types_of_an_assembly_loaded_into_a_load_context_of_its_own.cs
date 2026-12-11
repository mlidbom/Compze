using System.Reflection;
using System.Runtime.Loader;
using Compze.Must;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// A plugin's assembly is loaded into an <see cref="AssemblyLoadContext"/> of its own, where its types are other types than those of the<br/>
/// same assembly loaded into the default context. A type map built from it gives an array or a constructed generic type of its types the<br/>
/// id the same type has in the default context, whichever contextual reflection context is current. The specifications' own assembly,<br/>
/// loaded again into a context of its own, stands in for the plugin's.
/// </summary>
public sealed class When_a_type_map_maps_the_types_of_an_assembly_loaded_into_a_load_context_of_its_own : IDisposable
{
   static readonly Type[] ArraysAndConstructedGenericTypesOfItsMappedTypes =
   [
      typeof(RegistrationTestEntity[]),
      typeof(RegistrationTestEntity[,][]),
      typeof(List<RegistrationTestEntity>),
      typeof(Dictionary<string, List<RegistrationTestEntity>[]>),
      typeof(RegistrationTestGeneric<int>),
      typeof(RegistrationTestGeneric<RegistrationTestEntity>[])
   ];

   static readonly Type[] ArraysAndConstructedGenericTypesOfAnUnmappedTypeOfIt =
   [
      typeof(AnUnmappedType[]),
      typeof(List<AnUnmappedType>),
      typeof(RegistrationTestGeneric<AnUnmappedType>)
   ];

   readonly AssemblyLoadContext _thatContext = new(nameof(When_a_type_map_maps_the_types_of_an_assembly_loaded_into_a_load_context_of_its_own), isCollectible: true);
   readonly Assembly _theAssemblyInThatContext;
   readonly ITypeMap _theMapOfThatContext;
   readonly ITypeMap _theMapOfTheDefaultContext = new TypeMapBuilder().MapTypesFromAssemblyContaining<RegistrationTestEntity>().Build();

   public When_a_type_map_maps_the_types_of_an_assembly_loaded_into_a_load_context_of_its_own()
   {
      _theAssemblyInThatContext = _thatContext.LoadFromAssemblyPath(typeof(RegistrationTestEntity).Assembly.Location);
      _theMapOfThatContext = new TypeMapBuilder().MapTypesFromAssembly(_theAssemblyInThatContext).Build();
   }

   public void Dispose() => _thatContext.Unload();

   [XF] public void its_types_are_other_types_than_those_of_the_default_context() =>
      TheSameTypeInThatContext(typeof(RegistrationTestEntity)).Must().NotBe(typeof(RegistrationTestEntity));

   [XF] public void TryGetId_gives_each_array_and_constructed_generic_type_of_its_mapped_types_the_id_it_has_in_the_default_context() =>
      ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(it => TheIdTryGetIdGives(TheSameTypeInThatContext(it)))
                                                      .Must().SequenceEqual(ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(TheIdInTheDefaultContext));

   [XF] public void GetId_gives_each_array_and_constructed_generic_type_of_its_mapped_types_the_id_it_has_in_the_default_context() =>
      ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(it => _theMapOfThatContext.GetId(TheSameTypeInThatContext(it)).CanonicalString)
                                                      .Must().SequenceEqual(ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(TheIdInTheDefaultContext));

   [XF] public void in_that_contexts_contextual_reflection_TryGetId_gives_each_array_and_constructed_generic_type_of_its_mapped_types_the_id_it_has_in_the_default_context()
   {
      var theIdsInTheDefaultContext = ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(TheIdInTheDefaultContext).ToList();
      using(_thatContext.EnterContextualReflection())
         ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(it => TheIdTryGetIdGives(TheSameTypeInThatContext(it)))
                                                         .Must().SequenceEqual(theIdsInTheDefaultContext);
   }

   [XF] public void GetId_reads_the_id_of_each_array_and_constructed_generic_type_of_its_mapped_types_back_as_that_type() =>
      ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(it => _theMapOfThatContext.GetId(_theMapOfThatContext.GetId(TheSameTypeInThatContext(it)).CanonicalString).Type)
                                                      .Must().SequenceEqual(ArraysAndConstructedGenericTypesOfItsMappedTypes.Select(TheSameTypeInThatContext));

   [XF] public void TryGetId_gives_no_id_to_an_array_or_a_constructed_generic_type_of_an_unmapped_type_of_it() =>
      ArraysAndConstructedGenericTypesOfAnUnmappedTypeOfIt.Select(it => TheIdTryGetIdGives(TheSameTypeInThatContext(it)))
                                                          .Must().SequenceEqual(ArraysAndConstructedGenericTypesOfAnUnmappedTypeOfIt.Select(_ => (string?)null));

   [XF] public void GetId_refuses_an_array_of_an_unmapped_type_of_it_naming_the_type_that_is_not_mapped() =>
      Invoking(() => _theMapOfThatContext.GetId(TheSameTypeInThatContext(typeof(AnUnmappedType[]))))
        .Must().Throw<InvalidOperationException>()
        .Which.Message.Must().Satisfy(it => it.Contains(typeof(AnUnmappedType).FullName!, StringComparison.Ordinal) && it.Contains("is not mapped", StringComparison.Ordinal));

   string? TheIdTryGetIdGives(Type type) => _theMapOfThatContext.TryGetId(type, out var id) ? id.CanonicalString : null;

   string TheIdInTheDefaultContext(Type type) => _theMapOfTheDefaultContext.GetId(type).CanonicalString;

   ///<summary><paramref name="type"/>, made of the types of the assembly in that context where it is made of the types of the specifications'<br/>
   /// own assembly in the default context.</summary>
   Type TheSameTypeInThatContext(Type type)
   {
      if(type.IsArray)
      {
         var itemsType = TheSameTypeInThatContext(type.GetElementType()!);
         return type.IsSZArray ? itemsType.MakeArrayType() : itemsType.MakeArrayType(type.GetArrayRank());
      }

      if(type.IsConstructedGenericType)
         return TheSameTypeInThatContext(type.GetGenericTypeDefinition()).MakeGenericType([..type.GetGenericArguments().Select(TheSameTypeInThatContext)]);

      return type.Assembly == typeof(RegistrationTestEntity).Assembly
                ? _theAssemblyInThatContext.GetType(type.FullName!, throwOnError: true)!
                : type;
   }

   public class AnUnmappedType;
}
