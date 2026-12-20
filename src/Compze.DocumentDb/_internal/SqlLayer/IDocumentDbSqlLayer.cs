using System.Data.Common;

namespace Compze.DocumentDb._internal.SqlLayer;

interface IDocumentDbSqlLayer
{
   DocumentKeyMutation.Result Update(WriteRow row, DocumentKeyMutation mutation);
   IReadOnlyList<(int TypeId, string? Value)> GetValues(string key, DocumentTypeFilter filter, bool useUpdateLock);
   IReadOnlyCollection<int> GetStoredIds(string key);
   DocumentKeyMutation.Result Add(WriteRow row, DocumentKeyMutation mutation);
   DocumentKeyMutation.Result Remove(string key, DocumentKeyMutation mutation);
   IReadOnlyList<ReadKey> GetAllKeys(DocumentTypeFilter filter);
   IReadOnlyList<ReadRow> GetAll(IEnumerable<Guid> ids, DocumentTypeFilter filter);
   IReadOnlyList<ReadRow> GetAll(DocumentTypeFilter filter);

   public readonly struct ReadKey(string key, bool isAmbiguous)
   {
      internal string Key { get; } = key;
      internal bool IsAmbiguous { get; } = isAmbiguous;
      internal static string Columns(DocumentTypeFilter filter) => $"{DocumentTableSchemaStrings.Id}, {filter.IsAmbiguousKey}";
      internal static ReadKey Read(DbDataReader reader) => new(reader.GetString(0), reader.GetInt32(1) != 0);
   }

   public sealed class ReadRow(ReadKey key, string serializedDocument)
   {
      internal ReadKey Key { get; } = key;
      internal string SerializedDocument { get; } = serializedDocument;
      internal static string Columns(DocumentTypeFilter filter) => $"{ReadKey.Columns(filter)}, {DocumentTableSchemaStrings.Value}";
      internal static ReadRow Read(DbDataReader reader) => new(ReadKey.Read(reader), reader.GetString(2));
   }

   public sealed class WriteRow(string id, string serializedDocument, DateTime updateTime, int typeId)
   {
      internal string Id { get; } = id;
      internal string SerializedDocument { get; } = serializedDocument;
      internal DateTime UpdateTime { get; } = updateTime;
      internal int TypeId { get; } = typeId;
   }

   public static class DocumentTableSchemaStrings
   {
      public const string TableName = "Store";
      public const string Id = "Id"; //Not nameof so that code refactoring does not break storage
      public const string ValueTypeId = "ValueTypeId"; //Not nameof so that code refactoring does not break storage
      public const string Created = "Created"; //Not nameof so that code refactoring does not break storage
      public const string Updated = "Updated"; //Not nameof so that code refactoring does not break storage
      public const string Value = "Value"; //Not nameof so that code refactoring does not break storage
   }
}