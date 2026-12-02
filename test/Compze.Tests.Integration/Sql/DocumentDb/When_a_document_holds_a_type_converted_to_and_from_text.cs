using System.ComponentModel;
using System.Globalization;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using static Compze.Tests.Integration.Sql.DocumentDb.DocumentStoredByEitherSerializer;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_a_document_holds_a_type_converted_to_and_from_text
{
   static readonly RowId First = new("2030-01-02T03:04:05.000+01:00");
   static readonly RowId Second = new("row/\"two\"");

   [PCTSerializer] public void both_serializers_read_a_member_and_list_items_from_the_converters_text() =>
      StoreAndRead(new Document { Id = First, Ids = [First, Second] }, read =>
      {
         read.Id.Must().Be(First);
         read.Ids.Must().SequenceEqual([First, Second]);
      });

   [PCTSerializer] public void both_serializers_read_dictionary_keys_and_values_from_the_converters_text() =>
      StoreAndRead(new Document { Links = { [Second] = First } }, read => read.Links[Second].Must().Be(First));

   [PCTSerializer] public void writing_it_behind_object_is_refused_because_its_text_has_no_room_for_its_type_id() =>
      Invoking(() => Store(new Document { Untyped = First })).Must().Throw<Exception>().Which.ToString()
         .Must().Contain("written as a single value").Contain(typeof(RowId).FullName!);

   internal sealed class Document
   {
      public RowId? Id { get; set; }
      public RowId[] Ids { get; set; } = [];
      public Dictionary<RowId, RowId> Links { get; } = [];
      public object? Untyped { get; set; }
   }

   [TypeConverter(typeof(TextConverter))]
   public readonly struct RowId(string text) : IEquatable<RowId>
   {
      readonly string _text = text;

      public bool Equals(RowId other) => _text == other._text;
      public override bool Equals(object? obj) => obj is RowId id && Equals(id);
      public override int GetHashCode() => _text?.GetHashCode(StringComparison.Ordinal) ?? 0;
      public static bool operator ==(RowId left, RowId right) => left.Equals(right);
      public static bool operator !=(RowId left, RowId right) => !left.Equals(right);

      public sealed class TextConverter : TypeConverter
      {
         public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string);
         public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string);

         public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => new RowId((string)value);
         public override object ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) => ((RowId)value!)._text;
      }
   }
}
