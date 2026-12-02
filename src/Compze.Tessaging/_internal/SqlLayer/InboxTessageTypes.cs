using System.Data.Common;
using System.Globalization;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.SqlLayer;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The database-local type IDs that can occur in failed rows of this inbox. Its endpoint alone marks rows.<br/>
/// At startup only unhandled and failed rows can still be marked failed. Each later mark contributes its type before the mark commits.</summary>
sealed class InboxTessageTypes
{
   readonly IThreadShared<HashSet<int>> _internedIds = IThreadShared.New(new HashSet<int>());

   internal void Include(int internedId) => _internedIds.Locked(it => it.Add(internedId));

   internal async Task<Unit> ReadExistingAsync(DbCommand command, EndpointTableSet tables)
   {
      command.CommandText = $"SELECT DISTINCT {Tessage.TypeId} FROM {tables.InboxTessages} WHERE {Tessage.Status} IN ({(int)InboxTessageStatus.UnHandled}, {(int)InboxTessageStatus.Failed})";
      var reader = await command.ExecuteReaderAsync().caf();
      await using var _ = reader.caf();
      while(await reader.ReadAsync().caf()) Include(reader.GetInt32(0));
      return unit;
   }

   ///<summary>The SQL predicate for the stored types whose application tessage is assignable to <paramref name="tessageType"/>.<br/>
   /// A publisher wrapper carries its tevent's runtime type as its type argument.</summary>
   internal string SqlCondition(Type? tessageType, Func<int, TypeId> resolve)
   {
      if(tessageType == null) return "";
      var ids = _internedIds.Locked(it => it.ToArray());
      var matchingIds = ids.Where(id => tessageType.IsAssignableFrom(ApplicationTessageType(resolve(id).Type)))
                           .Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray();
      return matchingIds.Length == 0 ? "AND 1 = 0" : $"AND {Tessage.TypeId} IN ({string.Join(", ", matchingIds)})";
   }

   internal static Type ApplicationTessageType(Type storedType) =>
      storedType.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(IPublisherTevent<>))?.GenericTypeArguments[0] ?? storedType;
}
