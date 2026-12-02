using System.Data.Common;
using System.Globalization;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.SqlLayer;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The database-local type IDs of failed tessages. A failed publisher wrapper may carry a more specific tevent than its<br/>
/// declared type. Its mark records that tevent's type when known. All other marks use the type declared in the stored tessage.</summary>
sealed class InboxTessageTypes
{
   sealed class KnownTypes
   {
      internal HashSet<int> Stored { get; } = [];
      internal HashSet<int> Wrapped { get; } = [];
      internal bool Loaded { get; set; }
   }

   readonly IThreadShared<KnownTypes> _known = IThreadShared.New(new KnownTypes());
   internal bool Loaded => _known.Locked(it => it.Loaded);

   internal void Include(int storedType, int? wrappedType) => _known.Locked(it =>
   {
      if(wrappedType is {} wrapped) it.Wrapped.Add(wrapped);
      else it.Stored.Add(storedType);
   });

   internal async Task<Unit> ReadExistingAsync(DbCommand command, EndpointTableSet tables)
   {
      command.CommandText = $"SELECT DISTINCT {Tessage.TypeId}, {Tessage.FailedWrappedTeventTypeId} FROM {tables.InboxTessages} WHERE {Tessage.Status} = {(int)InboxTessageStatus.Failed}";
      var reader = await command.ExecuteReaderAsync().caf();
      await using var _ = reader.caf();
      var stored = new HashSet<int>();
      var wrapped = new HashSet<int>();
      while(await reader.ReadAsync().caf())
      {
         if(await reader.IsDBNullAsync(1).caf()) stored.Add(reader.GetInt32(0));
         else wrapped.Add(reader.GetInt32(1));
      }
      _known.Locked(it =>
      {
         it.Stored.UnionWith(stored);
         it.Wrapped.UnionWith(wrapped);
         it.Loaded = true;
      });
      return unit;
   }

   internal string SqlCondition(Type? tessageType, Func<int, TypeId> resolve)
   {
      if(tessageType == null) return "";
      var ids = _known.Locked(it => (Stored: it.Stored.ToArray(), Wrapped: it.Wrapped.ToArray()));
      var conditions = new List<string>(2);
      var stored = MatchingIds(ids.Stored, id => DeclaredApplicationType(resolve(id).Type));
      if(stored.Length > 0) conditions.Add($"({Tessage.FailedWrappedTeventTypeId} IS NULL AND {Tessage.TypeId} IN ({stored}))");
      var wrapped = MatchingIds(ids.Wrapped, id => resolve(id).Type);
      if(wrapped.Length > 0) conditions.Add($"{Tessage.FailedWrappedTeventTypeId} IN ({wrapped})");
      return conditions.Count == 0 ? "AND 1 = 0" : $"AND ({string.Join(" OR ", conditions)})";

      string MatchingIds(int[] candidates, Func<int, Type> applicationType) =>
         string.Join(", ", candidates.Where(id => tessageType.IsAssignableFrom(applicationType(id))).Select(id => id.ToString(CultureInfo.InvariantCulture)));
   }

   internal static Type DeclaredApplicationType(Type storedType) =>
      storedType.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(IPublisherTevent<>))?.GenericTypeArguments[0] ?? storedType;
}
