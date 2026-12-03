using System.Globalization;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb._internal.SqlLayer;

/// <summary>The stored ids that currently resolve to one concrete document type, including ids of types
/// merged into it with <see cref="IAssemblyTypeMappingRegistrar.ReadRetiredTypeAs{T}"/>.</summary>
sealed class DocumentTypeFilter(TypeId type, ITypeIdInterner interner)
{
   readonly Type _type = type.Type;
   readonly IReadOnlyCollection<int> _ids = interner.InternedIdsOf(type);

   internal bool IsEmpty => _ids.Count == 0;
   internal string SqlPredicate => $"{Schema.ValueTypeId} IN ({string.Join(",", _ids.Select(it => it.ToString(CultureInfo.InvariantCulture)))})";
   internal string KeyPredicate => $"{Schema.Id} = @{Schema.Id} AND {SqlPredicate}";

   /// <summary>Uses the document column's own collation to identify colliding keys in a bulk result.</summary>
   internal string IsAmbiguousKey => _ids.Count == 1 ? "0" : $"CASE WHEN COUNT(*) OVER (PARTITION BY {Schema.Id}) > 1 THEN 1 ELSE 0 END";

   /// <summary>An update or deletion must match exactly one physical row. The count is tested in the
   /// mutation itself, so a collision cannot make the statement change either document.</summary>
   internal string UniqueKeyPredicate => _ids.Count == 1 ? KeyPredicate : $"{KeyPredicate} AND 1 = (SELECT MatchingCount FROM ({CountMatchingDocuments}) MatchingDocuments)";

   /// <summary>The primary key protects an ordinary insert. With several readable ids, the insert also
   /// checks the key across them all in the same statement.</summary>
   internal string InsertValues(string parameters) => _ids.Count == 1
      ? $"VALUES ({parameters})"
      : $"SELECT {parameters} FROM ({CountMatchingDocuments}) MatchingDocuments WHERE MatchingCount = 0";

   // The aggregate inside the derived table also permits MySQL to read the table it is modifying.
   string CountMatchingDocuments =>
      $"SELECT COUNT(*) AS MatchingCount FROM {Schema.TableName} WHERE {KeyPredicate}";

   internal void AssertUnambiguous(string key, int count)
   {
      if(count > 1) throw CollidingKeys([key]);
   }

   internal void AssertUnambiguousKey(string key, IDocumentDbSqlLayer sqlLayer)
   {
      if(_ids.Count > 1) AssertUnambiguous(key, sqlLayer.Count(key, this));
   }

   internal void AssertKeysAreUnique(IEnumerable<IDocumentDbSqlLayer.ReadKey> keys)
   {
      if(_ids.Count < 2) return;
      var duplicates = keys.Where(it => it.IsAmbiguous).Select(it => it.Key).Distinct(StringComparer.Ordinal).ToArray();
      if(duplicates.Length > 0) throw CollidingKeys(duplicates);
   }

   InvalidOperationException CollidingKeys(string[] keys) => new(
      $"Multiple documents resolve to '{_type}' for the following keys: {string.Join(", ", keys)}. "
    + "Remove the ReadRetiredTypeAs declaration, resolve the duplicate keys, then declare the merge again.");
}
