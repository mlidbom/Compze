using System.Data.Common;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using Compze.Tessaging._private.SqlLayer;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;
using Tessage = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The types of the inbox's failed tessages, by the database-local type IDs their rows hold. A failed publisher wrapper may<br/>
/// carry a more specific tevent than its declared type. Its mark records that tevent's type when known. All other marks use the type<br/>
/// declared in the stored tessage.</summary>
///<remarks>A type can be gone: deleted from this deployment's code since the tessage was stored, or no longer mapped. Resolving the ID<br/>
/// of such a type reads every type ID in the database, so the type IDs of a row are resolved once, however many rows hold the same.<br/>
/// <see cref="IncludeExisting"/> resolves them again.</remarks>
sealed partial class InboxTessageTypes(InboxTessageTypes.TryResolve tryResolve, Func<int, string?> findLastKnownName)
{
   internal delegate bool TryResolve(int internedId, [NotNullWhen(true)] out TypeId? typeId);
   readonly TryResolve _tryResolve = tryResolve;
   readonly Func<int, string?> _findLastKnownName = findLastKnownName;

   readonly IThreadShared<Dictionary<(int Stored, int? Wrapped), FailedTessageType>> _known = IThreadShared.New(new Dictionary<(int Stored, int? Wrapped), FailedTessageType>());

   internal FailedTessageType GetFailedTessageType(int storedId, int? wrappedId)
   {
      if(_known.Locked(it => it.GetValueOrDefault((storedId, wrappedId))) is {} known) return known;
      var resolved = Resolve(storedId, wrappedId);
      _known.Locked(it => it[(storedId, wrappedId)] = resolved);
      return resolved;
   }

   internal void Include(int storedId, TypeId storedType, int? wrappedId, TypeId? wrappedType) =>
      _known.Locked(it => it[(storedId, wrappedId)] = FailedTessageType.Create(storedType, wrappedType));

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
   /// connection of its own.</summary>
   internal void IncludeExisting(IEnumerable<(int Stored, int? Wrapped)> ids)
   {
      var resolved = ids.Select(id => (Ids: id, Type: Resolve(id.Stored, id.Wrapped))).ToList();
      _known.Locked(it =>
      {
         foreach(var (id, type) in resolved) it[id] = type;
      });
   }

   ///<summary>The condition that selects the failed tessages assignable to <paramref name="tessageType"/>, or every one when it is null.<br/>
   /// A tessage of a type that is gone is assignable to none.</summary>
   internal string SqlCondition(Type? tessageType)
   {
      if(tessageType == null) return "";
      var known = _known.Locked(it => it.ToList());
      var matches = known.Where(it => tessageType.IsAssignableFrom(it.Value.ApplicationType)).Select(it => it.Key).ToList();
      var stored = matches.Where(it => it.Wrapped == null).Select(it => it.Stored).ToList();
      var wrapped = matches.Where(it => it.Wrapped != null).Select(it => it.Wrapped!.Value).ToList();
      if(stored.Count == 0 && wrapped.Count == 0) return "AND 1 = 0";

      var conditions = new List<string>(2);
      if(stored.Count > 0) conditions.Add($"({Tessage.FailedWrappedTeventTypeId} IS NULL AND {Tessage.TypeId} IN ({SqlList(stored)}))");
      if(wrapped.Count > 0) conditions.Add($"{Tessage.FailedWrappedTeventTypeId} IN ({SqlList(wrapped)})");
      var typeCondition = $"AND ({string.Join(" OR ", conditions)})";

      //Excludes the wrappers that are gone, rather than select those of the matches: a recovered row may hold an older interned ID
      //for its wrapper's type than the one its mark included.
      var gone = known.Where(it => it.Value.IsStoredTypeGone).Select(it => it.Key.Stored).ToList();
      return gone.Count == 0 ? typeCondition : $"{typeCondition} AND {Tessage.TypeId} NOT IN ({SqlList(gone)})";

      static string SqlList(IEnumerable<int> ids) => string.Join(", ", ids.Distinct().Select(it => it.ToString(CultureInfo.InvariantCulture)));
   }

   FailedTessageType Resolve(int storedId, int? wrappedId)
   {
      if(!_tryResolve(storedId, out var storedType)) return FailedTessageType.CreateGone(GetLastKnownName(storedId));
      if(wrappedId is not {} id) return FailedTessageType.Create(storedType, wrappedType: null);
      return _tryResolve(id, out var wrappedType)
                ? FailedTessageType.Create(storedType, wrappedType)
                : FailedTessageType.CreateWithGoneWrappedType(storedType, GetLastKnownName(id));
   }

   string GetLastKnownName(int internedId) =>
      _findLastKnownName(internedId) ?? throw new InvalidOperationException($"The inbox stores a tessage of the type interned as {internedId}, and its database has no record of that type.");
}
