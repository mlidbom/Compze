using System.Globalization;
using Compze.TypeIdentifiers;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb._internal.SqlLayer;

/// <summary>The stored ids that currently resolve to one concrete document type, including ids of types
/// merged into it with <see cref="IAssemblyTypeMappingRegistrar.ReadRetiredTypeAs{T}"/>.</summary>
sealed class DocumentTypeFilter(TypeId type, IReadOnlyCollection<int> readableIds)
{
   readonly Type _type = type.Type;
   readonly IReadOnlyCollection<int> _ids = readableIds;

   internal bool IsEmpty => _ids.Count == 0;
   internal string SqlPredicate => $"{Schema.ValueTypeId} IN ({string.Join(",", _ids.Select(it => it.ToString(CultureInfo.InvariantCulture)))})";

   internal string ValueOfKnownType => IsEmpty ? "NULL" : $"CASE WHEN {SqlPredicate} THEN {Schema.Value} END";

   /// <summary>Uses the document column's own collation to identify colliding keys in a bulk result.</summary>
   internal string IsAmbiguousKey => _ids.Count == 1 ? "0" : $"CASE WHEN COUNT(*) OVER (PARTITION BY {Schema.Id}) > 1 THEN 1 ELSE 0 END";

   internal void AssertKeysAreUnique(IEnumerable<IDocumentDbSqlLayer.ReadKey> keys)
   {
      if(_ids.Count < 2) return;
      var duplicates = keys.Where(it => it.IsAmbiguous).Select(it => it.Key).Distinct(StringComparer.Ordinal).ToArray();
      if(duplicates.Length > 0) throw CollidingKeys(_type, duplicates);
   }

   internal static InvalidOperationException CollidingKeys(Type type, string[] keys) => new(
      $"Multiple documents resolve to '{type}' for the following keys: {string.Join(", ", keys)}. "
    + "Remove the ReadRetiredTypeAs declaration, resolve the duplicate keys, then declare the merge again.");
}
