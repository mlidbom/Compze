using Compze.Abstractions;
using Compze.Must;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable CA1052

namespace Compze.TypeIdentifiers.Specifications;

///<summary>The type map refuses an identity to a type that nothing reading stored data could build back from it, so that a value of it fails<br/>
/// when written, rather than when read: a type the compiler makes, or a non-public type of .NET's own.</summary>
public class A_type_no_reader_could_build_from_stored_data
{
   static ITypeMap TheTypeMap() => new TypeMapBuilder().MapTypesFromAssembly(typeof(EntityId).Assembly).Build();

   static Type TypeOf<TDeclared>(TDeclared value) => value!.GetType();

   static IEnumerable<int> ASequenceOfAYieldMethod()
   {
      yield return 1;
   }

   static readonly Type AnAnonymousType = new { Name = "Kana" }.GetType();
   static readonly Type TheListOfACollectionExpression = TypeOf<IReadOnlyList<int>>([1, 2]);
   static readonly Type TheSequenceOfAYieldMethod = ASequenceOfAYieldMethod().GetType();
   static readonly Type TheSequenceOfALinqQuery = TypeOf(new[] { 1, 2 }.Select(it => it + 1));

   public class made_by_the_compiler : A_type_no_reader_could_build_from_stored_data
   {
      [XF] public void as_an_anonymous_type_is_refused_saying_why() =>
         Invoking(() => TheTypeMap().GetId(AnAnonymousType)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("is made by the compiler");

      [XF] public void as_the_list_of_a_collection_expression_is_refused_saying_why() =>
         Invoking(() => TheTypeMap().GetId(TheListOfACollectionExpression)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("is made by the compiler");

      [XF] public void as_the_sequence_of_a_yield_method_is_refused_saying_why() =>
         Invoking(() => TheTypeMap().GetId(TheSequenceOfAYieldMethod)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("is made by the compiler");

      [XF] public void as_the_items_of_a_list_is_refused_saying_why() =>
         Invoking(() => TheTypeMap().GetId(typeof(List<>).MakeGenericType(AnAnonymousType))).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("is made by the compiler");

      [XF] public void is_not_given_an_id_by_TryGetId() => TheTypeMap().TryGetId(TheListOfACollectionExpression, out _).Must().BeFalse();
   }

   public class non_public_of_dotnets_own : A_type_no_reader_could_build_from_stored_data
   {
      [XF] public void as_the_sequence_of_a_linq_query_is_refused_saying_why() =>
         Invoking(() => TheTypeMap().GetId(TheSequenceOfALinqQuery)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("is one of .NET's non-public types");

      [XF] public void is_not_given_an_id_by_TryGetId() => TheTypeMap().TryGetId(TheSequenceOfALinqQuery, out _).Must().BeFalse();
   }

   public class a_generic_types_parameter : A_type_no_reader_could_build_from_stored_data
   {
      static readonly Type AListOfADictionarysKeyParameter = typeof(List<>).MakeGenericType(typeof(Dictionary<,>).GetGenericArguments()[0]);

      [XF] public void as_the_items_of_a_list_is_refused_saying_why() =>
         Invoking(() => TheTypeMap().GetId(AListOfADictionarysKeyParameter)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("is a generic type's or method's parameter");

      [XF] public void as_the_items_of_a_list_is_not_given_an_id_by_TryGetId() => TheTypeMap().TryGetId(AListOfADictionarysKeyParameter, out _).Must().BeFalse();
   }

   public class unlike_the_public_collections_of_dotnets_own : A_type_no_reader_could_build_from_stored_data
   {
      [XF] public void a_list_is_given_an_id() => TheTypeMap().GetId(typeof(List<int>)).Type.Must().Be(typeof(List<int>));

      [XF] public void an_array_is_given_an_id() => TheTypeMap().GetId(typeof(int[])).Type.Must().Be(typeof(int[]));
   }
}
