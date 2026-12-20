using System.Data.Common;
using System.Globalization;
using Compze.TypeIdentifiers;
using Compze.Internals.TypeIdentifiers.Interning;
using Schema = Compze.DocumentDb._internal.SqlLayer.IDocumentDbSqlLayer.DocumentTableSchemaStrings;

namespace Compze.DocumentDb._internal.SqlLayer;

/// <summary>A mutation may disregard only type ids actually seen at this document key and resolved as
/// another type or found unmapped in this deployment. Both retain their rows. An id the caller has yet to
/// examine prevents the mutation until the caller has looked it up.</summary>
sealed class DocumentKeyMutation
{
   readonly IReadOnlyCollection<int> _matching;
   readonly IReadOnlyCollection<int> _other;

   internal DocumentKeyMutation(TypeId requestedType, ITypeIdInterner interner, IReadOnlyCollection<int> observedIds)
   {
      var matching = interner.GetLoadedInternedIds(requestedType).ToHashSet();
      var other = new List<int>();
      foreach(var id in observedIds)
      {
         if(interner.TryGetTypeId(id, out var type) && type == requestedType) matching.Add(id);
         else other.Add(id);
      }

      _matching = matching;
      _other = other;
   }

   // The aggregate inside the derived table also permits MySQL to read the table it is modifying.
   string CountPossibleMatches => $"SELECT COUNT(*) AS MatchingCount FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}"
                               + (_other.Count == 0 ? "" : $" AND {Schema.ValueTypeId} NOT IN ({SqlIds(_other)})");

   internal string UniqueKeyPredicate => _matching.Count == 0 ? "1 = 0"
      : $"{Schema.Id} = @{Schema.Id} AND {Schema.ValueTypeId} IN ({SqlIds(_matching)}) AND 1 = (SELECT MatchingCount FROM ({CountPossibleMatches}) MatchingDocuments)";

   internal string InsertValues(string parameters) =>
      $"SELECT {parameters} FROM ({CountPossibleMatches}) MatchingDocuments WHERE MatchingCount = 0";

   static string SqlIds(IEnumerable<int> ids) => string.Join(",", ids.Select(it => it.ToString(CultureInfo.InvariantCulture)));

   /// <summary>Appends to <paramref name="command"/>, which holds the mutation, the queries of its <see cref="Result"/>, which<br/>
   /// <see cref="ReadResult"/> reads: <paramref name="affectedRows"/>, an expression of the rows the mutation affected, such as<br/>
   /// <c>@@ROWCOUNT</c>, and the key-index lookup. The mutation and the lookup travel in one batch. The caller can resolve an<br/>
   /// unexpected id after closing this connection and retry with the identities it has now seen.</summary>
   /// <remarks>Not for PostgreSQL: Npgsql sends a batch's statements after the first from the thread pool, so a synchronous batch
   /// waits for a free pool thread. <c>PgSqlDocumentDbSqlLayer</c> sends the mutation and the lookup as two commands.</remarks>
   internal static void AppendResultQueries(DbCommand command, string affectedRows)
   {
#pragma warning disable CA2100 //review: The document db's sql layers wrote the command's SQL and pass affectedRows as a constant, such as @@ROWCOUNT: every value is a parameter, and the type ids are integers it formats.
      command.CommandText = $"{command.CommandText}; SELECT {affectedRows}; SELECT {Schema.ValueTypeId} FROM {Schema.TableName} WHERE {Schema.Id} = @{Schema.Id}";
#pragma warning restore CA2100
   }

   /// <summary>The <see cref="Result"/> that <paramref name="reader"/> reads, of the queries <see cref="AppendResultQueries"/> appended.</summary>
   internal static Result ReadResult(DbDataReader reader)
   {
      if(!reader.Read()) throw new InvalidOperationException("The document mutation did not return its affected row count.");
      var changed = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture) > 0;
      if(!reader.NextResult()) throw new InvalidOperationException("The document mutation did not return the stored type ids at its key.");
      var ids = new List<int>();
      while(reader.Read()) ids.Add(reader.GetInt32(0));
      return new Result(changed, ids);
   }

   internal sealed class Result(bool changed, IReadOnlyCollection<int> storedIds)
   {
      internal bool Changed { get; } = changed;
      internal IReadOnlyCollection<int> StoredIds { get; } = storedIds;
   }
}
