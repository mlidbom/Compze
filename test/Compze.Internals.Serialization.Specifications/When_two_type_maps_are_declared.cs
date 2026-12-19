using Compze.TypeIdentifiers;
using static Compze.Must.MustActions;

namespace Compze.Internals.Serialization.Specifications;

///<summary>Serializers for type maps declared alike write and read values alike, and each serializer writes and reads by the declarations<br/>
/// of its own type map: in each case a serializer for the first type map has written a value, and so built what it writes with, before<br/>
/// the second type map is built.</summary>
public class When_two_type_maps_are_declared
{
   static readonly HoldsAValue AParcelOfBooks = new(new Parcel("books"));

   static ICompzeSerializer ASerializerFor(Func<TypeMapBuilder, TypeMapBuilder> declarations) => ICompzeSerializer.For(declarations(new TypeMapBuilder()).Build());

   static TypeMapBuilder MappingThisAssembly(TypeMapBuilder types) => types.MapTypesFromAssemblyContaining<Parcel>();
   static TypeMapBuilder MappingNothingMore(TypeMapBuilder types) => types;

   public class that_are_alike : When_two_type_maps_are_declared
   {
      readonly ICompzeSerializer _second;
      readonly string _writtenByTheFirst;
      readonly string _writtenByTheSecond;

      public that_are_alike()
      {
         _writtenByTheFirst = ASerializerFor(MappingThisAssembly).Serialize(AParcelOfBooks);
         _second = ASerializerFor(MappingThisAssembly);
         _writtenByTheSecond = _second.Serialize(AParcelOfBooks);
      }

      [XF] public void the_second_writes_a_value_as_the_first_did() => _writtenByTheSecond.Must().Be(_writtenByTheFirst);

      [XF] public void the_second_reads_back_the_value_the_first_wrote()
         => _second.Deserialize<HoldsAValue>(_writtenByTheFirst).Value.Must().Satisfy(it => it is Parcel { Contents: "books" });
   }

   public class where_only_the_first_maps_the_type_of_a_value : When_two_type_maps_are_declared
   {
      readonly ICompzeSerializer _second;
      readonly string _writtenByTheFirst;

      public where_only_the_first_maps_the_type_of_a_value()
      {
         _writtenByTheFirst = ASerializerFor(MappingThisAssembly).Serialize(AParcelOfBooks);
         _second = ASerializerFor(MappingNothingMore);
      }

      [XF] public void the_second_refuses_to_write_the_value_naming_its_type()
         => Invoking(() => _second.Serialize(AParcelOfBooks)).Must().Throw<Exception>().Which.ToString().Must().Contain(nameof(Parcel));

      [XF] public void the_second_refuses_to_read_the_value_the_first_wrote()
         => Invoking(() => _second.Deserialize<HoldsAValue>(_writtenByTheFirst)).Must().Throw<Exception>();
   }

   public class where_only_the_second_maps_the_type_of_a_value : When_two_type_maps_are_declared
   {
      readonly ICompzeSerializer _second;
      readonly string _writtenByTheSecond;

      public where_only_the_second_maps_the_type_of_a_value()
      {
         ASerializerFor(MappingNothingMore).Serialize(new Parcel("a parcel written as it is declared, which needs no type id"));
         _second = ASerializerFor(MappingThisAssembly);
         _writtenByTheSecond = _second.Serialize(AParcelOfBooks);
      }

      [XF] public void the_second_writes_the_value_with_the_GUID_its_type_is_mapped_to() => _writtenByTheSecond.Must().Contain(Parcel.Guid);

      [XF] public void the_second_reads_back_the_value_it_wrote()
         => _second.Deserialize<HoldsAValue>(_writtenByTheSecond).Value.Must().Satisfy(it => it is Parcel { Contents: "books" });
   }

   public class HoldsAValue(object value)
   {
      public object Value { get; } = value;
   }

   public class Parcel(string contents)
   {
      internal const string Guid = "79291f25-20d2-4d8e-8ec9-327b251f731e";
      public string Contents { get; } = contents;
   }
}
