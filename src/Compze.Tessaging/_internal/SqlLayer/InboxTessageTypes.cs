using System.Data.Common;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.SqlLayer;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The database-local type IDs of failed tessages. A failed publisher wrapper may carry a more specific tevent than its<br/>
/// declared type. Its mark records that tevent's type when known. All other marks use the type declared in the stored tessage.</summary>
sealed class InboxTessageTypes(Func<int, TypeId> resolve, InboxTessageTypes.TryResolve tryResolve)
{
   internal delegate bool TryResolve(int internedId, [NotNullWhen(true)] out TypeId? typeId);
   readonly Func<int, TypeId> _resolve = resolve;
   readonly TryResolve _tryResolve = tryResolve;

   internal TypeId StoredType(int id) => _resolve(id);

   internal Type? ApplicationType(int storedId, int? wrappedId)
   {
      if(!_tryResolve(wrappedId ?? storedId, out var type)) return null;
      return wrappedId == null ? DeclaredApplicationType(type.Type) : type.Type;
   }

   sealed class KnownTypes
   {
      internal Dictionary<int, Type> Stored { get; } = [];
      internal Dictionary<int, Type> Wrapped { get; } = [];

      internal void Include(int storedId, int? wrappedId, Type applicationType)
      {
         if(wrappedId is {} id) Wrapped[id] = applicationType;
         else Stored[storedId] = applicationType;
      }
   }

   readonly IThreadShared<KnownTypes> _known = IThreadShared.New(new KnownTypes());

   internal void Include(int storedId, Type storedType, int? wrappedId, Type? wrappedType) =>
      _known.Locked(it => it.Include(storedId, wrappedId, wrappedType ?? DeclaredApplicationType(storedType)));

   ///<summary>Sets <paramref name="command"/> up to query the distinct interned type IDs of the inbox's rows that are marked failed, and, with<br/>
   /// <paramref name="includeUnhandledTypes"/>, of those still unhandled: each row of its result is read by <see cref="ReadInternedTypeIds"/>.</summary>
   internal static void ConfigureInternedTypeIdQuery(DbCommand command, EndpointTableSet tables, bool includeUnhandledTypes)
   {
      //A recovered unhandled row may still hold an older interned ID for its type when it is marked failed.
      var statuses = includeUnhandledTypes ? $"{(int)InboxTessageStatus.Failed}, {(int)InboxTessageStatus.UnHandled}" : $"{(int)InboxTessageStatus.Failed}";
#pragma warning disable CA2100 //review: The endpoint's table name, which EndpointTableSet asserts is an identifier, and the integers of two statuses.
      command.CommandText = $"SELECT DISTINCT {Tessage.TypeId}, {Tessage.FailedWrappedTeventTypeId} FROM {tables.InboxTessages} WHERE {Tessage.Status} IN ({statuses})";
#pragma warning restore CA2100
   }

   ///<summary>The interned type IDs of the row <paramref name="reader"/> is at, of the query <see cref="ConfigureInternedTypeIdQuery"/> sets up.</summary>
   internal static (int Stored, int? Wrapped) ReadInternedTypeIds(DbDataReader reader) => (reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetInt32(1));

   ///<summary>Resolves the inbox's distinct type IDs after its reader and connection have closed. The interner may need a<br/>
   /// connection of its own. An identity that does not resolve in this deployment matches no typed tuery.</summary>
   internal void IncludeExisting(IEnumerable<(int Stored, int? Wrapped)> ids)
   {
      var resolved = ids.Select(id => (id.Stored, id.Wrapped, Type: ApplicationType(id.Stored, id.Wrapped))).ToList();
      _known.Locked(it =>
      {
         foreach(var id in resolved)
            if(id.Type is {} type) it.Include(id.Stored, id.Wrapped, type);
      });
   }

   internal string SqlCondition(Type? tessageType)
   {
      if(tessageType == null) return "";
      var matches = _known.Locked(it => (Stored: MatchingIds(it.Stored), Wrapped: MatchingIds(it.Wrapped)));
      var conditions = new List<string>(2);
      if(matches.Stored.Length > 0) conditions.Add($"({Tessage.FailedWrappedTeventTypeId} IS NULL AND {Tessage.TypeId} IN ({matches.Stored}))");
      if(matches.Wrapped.Length > 0) conditions.Add($"{Tessage.FailedWrappedTeventTypeId} IN ({matches.Wrapped})");
      return conditions.Count == 0 ? "AND 1 = 0" : $"AND ({string.Join(" OR ", conditions)})";

      string MatchingIds(Dictionary<int, Type> known) =>
         string.Join(", ", known.Where(it => tessageType.IsAssignableFrom(it.Value)).Select(it => it.Key.ToString(CultureInfo.InvariantCulture)));
   }

   static Type DeclaredApplicationType(Type storedType) =>
      storedType.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(IPublisherTevent<>))?.GenericTypeArguments[0] ?? storedType;
}
