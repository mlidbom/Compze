using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.Matrix;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
using static Compze.Tests.Integration.Sql.DocumentDb.DocumentStoredByEitherSerializer;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_Newtonsoft_refuses_a_collection_items_System_Text_Json_converter
{
   static readonly SessionId First = new("session-one");
   static readonly SessionId Second = new("session-two");

   [XF] public void the_bulk_reader_reads_a_previously_stored_array_with_both_values() =>
      ReadStored(new Sessions { Array = [First, Second] }).Array!.Must().SequenceEqual([First, Second]);

   [XF] public void the_bulk_reader_reads_a_previously_stored_read_only_list_with_both_values() =>
      ReadStored(new Sessions { ReadOnlyList = Array.AsReadOnly([First, Second]) }).ReadOnlyList!.Must().SequenceEqual([First, Second]);

   [XF] public void a_read_only_Newtonsoft_member_converter_cannot_bypass_the_write_refusal_even_for_an_empty_array() =>
      AssertNewtonsoftRefuses(new Sessions { Array = [] });

   [XF] public void Newtonsoft_still_refuses_to_store_a_read_only_list() =>
      AssertNewtonsoftRefuses(new Sessions { ReadOnlyList = Array.AsReadOnly([First, Second]) });

   static Sessions ReadStored(Sessions document)
   {
      using var root = Root();
      using(var writer = Documents(root, Serializer.SystemTextJson))
         writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(document));

      using var reader = Documents(root, Serializer.Newtonsoft);
      return reader.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAll<Sessions>().Single());
   }

   static void AssertNewtonsoftRefuses(Sessions document)
   {
      using var root = Root();
      using var writer = Documents(root, Serializer.Newtonsoft);
      Invoking(() => writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(document)))
        .Must().Throw<Exception>().Which.ToString().Must().Contain($"can't write {typeof(SessionId)}").Contain(typeof(StoredSessionIdAttribute).FullName!);
   }

   internal sealed class Sessions : IEntity
   {
      public EntityId Id { get; init; } = EntityId.New();
      [Newtonsoft.Json.JsonConverter(typeof(StoredArrayReader))]
      public SessionId[]? Array { get; init; }
      public ReadOnlyCollection<SessionId>? ReadOnlyList { get; init; }
   }

   public sealed class StoredArrayReader : Newtonsoft.Json.JsonConverter
   {
      public override bool CanConvert(Type objectType) => objectType == typeof(SessionId[]);
      public override bool CanWrite => false;
      public override object? ReadJson(Newtonsoft.Json.JsonReader reader, Type objectType, object? existingValue, Newtonsoft.Json.JsonSerializer serializer) =>
         serializer.Deserialize(reader, objectType);
      public override void WriteJson(Newtonsoft.Json.JsonWriter writer, object? value, Newtonsoft.Json.JsonSerializer serializer) => throw new NotSupportedException();
   }

   [StoredSessionId]
   internal sealed record SessionId(string Value);

   sealed class StoredSessionIdAttribute : JsonConverterAttribute
   {
      public override JsonConverter CreateConverter(Type typeToConvert) => new StoredSessionIdConverter();
   }

   ///<summary>Writes the object that Newtonsoft stored before it began refusing unsupported converters.</summary>
   sealed class StoredSessionIdConverter : JsonConverter<SessionId>
   {
      public override SessionId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
         new(JsonElement.ParseValue(ref reader).GetProperty("Value").GetString()!);

      public override void Write(Utf8JsonWriter writer, SessionId value, JsonSerializerOptions options)
      {
         writer.WriteStartObject();
         writer.WriteString("Value", value.Value);
         writer.WriteEndObject();
      }
   }
}
