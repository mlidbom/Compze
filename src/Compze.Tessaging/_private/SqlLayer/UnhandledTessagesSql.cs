using System.Globalization;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._private.SqlLayer;

///<summary>The SQL that deletes tessages an inbox hasn't handled yet, for a person to execute. Every database engine accepts it.</summary>
sealed class UnhandledTessagesSql(EndpointTableSet tables)
{
   ///<summary>The most IDs in one statement: SQL Server fails on a list of many thousands.</summary>
   const int MaxIdsPerStatement = 1000;

   readonly EndpointTableSet _tables = tables;

   internal string DeleteOfTypes(IEnumerable<GoneType> types) =>
      Delete($"{Tessage.TypeId} IN ({string.Join(", ", types.Select(it => it.InternedId.ToString(CultureInfo.InvariantCulture)))})");

   internal IReadOnlyList<string> DeleteWithIds(IEnumerable<TessageId> ids) =>
      [..ids.Chunk(MaxIdsPerStatement).Select(chunk => Delete($"{Tessage.TessageId} IN ({string.Join(", ", chunk.Select(it => $"'{it.Value:D}'"))})"))];

   string Delete(string condition) => $"DELETE FROM {_tables.InboxTessages} WHERE {Tessage.Status} = {(int)InboxTessageStatus.UnHandled} AND {condition};";
}
