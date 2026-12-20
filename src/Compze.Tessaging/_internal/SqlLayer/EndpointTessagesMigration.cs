using Compze.Abstractions;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging._private.SqlLayer;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>What a migration of a domain database's serialized data does with the inboxes and outboxes of the exactly-once endpoints in<br/>
/// the database's endpoint catalog, which each database engine's migrator of them runs in the engine's SQL: takes each endpoint's process<br/>
/// lock, as the endpoint does as it starts, checks that the type map has the type of every stored tessage, and rewrites each.</summary>
///<remarks>A tessage is read at the versions the database is at, as the endpoint reads it, and written by the endpoint's own serializer, at<br/>
/// the versions the build declares: an inbox reads a tevent another endpoint published skipping the members its type doesn't have, and<br/>
/// every other tessage, those of an outbox included, strictly. A tevent the endpoint scheduled to publish itself is stored as JSON inside<br/>
/// the tommand that publishes it, and is rewritten too.</remarks>
///<remarks>The other tables of an endpoint store no consumer's types, and are left as they are: the tommand runner's, the peers', and those of<br/>
/// the delivery streams.</remarks>
sealed class EndpointTessagesMigration
{
   //todo:compze: ISerializedDataMigration has each store's migrator write its own loop over a table's rows in batches by its key, in each
   //   database engine's migrator of each store. A method of it that runs those batches, given how to read the rows after a key, would
   //   leave each migrator only its SQL. Once it lands, replace the loops in the three migrators of the inboxes and outboxes.

   ///<summary>The store, as the messages of a migration name it.</summary>
   internal const string StoreName = "the inboxes and outboxes of the domain database's endpoints";

   ///<summary>How many rows a batch of a migration rewrites at most: see <c>ISerializedDataMigration.ExecuteBatchAsync</c>.</summary>
   internal const int RowsPerBatch = 1000;

   const string Purpose = "migrating the serialized data of the domain database";

   readonly ITessagingSqlLayer.IEndpointCatalogSqlLayer _catalog;
   readonly EndpointTableNumbering _numbering;
   readonly ITypeMap _typeMap;
   readonly Func<int, TypeId?> _typeIdOfAnInternedId;
   readonly TessagingSerializer _serializer;

   ///<param name="catalog">The database's endpoint catalog, which lists the endpoints and has their process locks.</param>
   ///<param name="numbering">The numbers by which the tables of the endpoints are named, in a database a test database pool set up.</param>
   ///<param name="typeMap">The types of the stored tessages.</param>
   ///<param name="typeIdOfAnInternedId">The <see cref="TypeId"/> of an interned type id, as the database's type id interner resolves it: null for<br/>
   /// one whose type the type map doesn't map.</param>
   internal EndpointTessagesMigration(ITessagingSqlLayer.IEndpointCatalogSqlLayer catalog, EndpointTableNumbering numbering, ITypeMap typeMap, Func<int, TypeId?> typeIdOfAnInternedId)
   {
      _catalog = catalog;
      _numbering = numbering;
      _typeMap = typeMap;
      _typeIdOfAnInternedId = typeIdOfAnInternedId;
      _serializer = new TessagingSerializer(typeMap);
   }

   ///<summary>The endpoints in the database's endpoint catalog, each with its tables.</summary>
   internal async Task<IReadOnlyList<EndpointInTheDatabase>> EndpointsAsync() =>
      [..(await _catalog.GetEntriesAsync().caf()).Select(it => new EndpointInTheDatabase(it.EndpointName, _numbering.TableSetOf(it.EndpointName, it.EndpointId)))];

   ///<summary>Takes the process lock of each endpoint in the catalog, as the endpoint takes it as it starts, and returns the holds, whose disposal<br/>
   /// releases them. Takes each at once, or fails, naming the endpoint and the process that runs it, and releases those it took.</summary>
   ///<remarks>Should the session holding one die meanwhile, an endpoint that starts is refused all the same: the domain database is marked as<br/>
   /// being migrated, and no container uses a marked database.</remarks>
   internal async Task<IAsyncDisposable> TakeExclusiveUseAsync()
   {
      var holds = new ProcessLockHolds();
      try
      {
         foreach(var endpoint in await EndpointsAsync().caf())
         {
            var lockName = EndpointProcessLock.LockNameOf(endpoint.Name);
            holds.Add(await _catalog.TryTakeProcessLockAsync(lockName, Purpose, onLockLostWhileHeld: _ => {}).caf()
                   ?? throw new InvalidOperationException(
                         $"The endpoint {endpoint.Name} runs, so the migration of the serialized data of the domain database {await _catalog.TheDatabaseAsync().caf()} rewrote nothing: "
                       + $"its process lock is held {await _catalog.ProcessLockHolderAsync(lockName).caf() ?? "by a process that hasn't recorded itself as its holder"}. "
                       + "Stop every process that uses the database, and run the migration again."));
         }

         return holds;
      }
      catch
      {
         await holds.DisposeAsync().caf();
         throw;
      }
   }

   ///<summary>Fails if the type map has no type of one of the tessages that the inboxes and outboxes of <paramref name="tables"/> store, with<br/>
   /// a message that names each such type, by its table, and says of one whose tessages there are all delivered that they can be deleted<br/>
   /// instead.</summary>
   internal void AssertTheTypesOfTheTessagesAreMapped(IReadOnlyList<StoredTessagesOfATable> tables)
   {
      var unmapped = tables.SelectMany(table => table.Types.Where(it => _typeIdOfAnInternedId(it.InternedId) is null).Select(type => (table, type))).ToList();
      if(unmapped.Count > 0)
         throw new InvalidOperationException(
            $"Tessages of types that the type map doesn't map are stored, so the migration of the domain database's serialized data rewrote nothing:{Environment.NewLine}"
          + string.Join(Environment.NewLine, unmapped.Select(it => $"The {it.table.Description}: {it.type.LastKnownName ?? $"the type interned as {it.type.InternedId}"}"
                                                                 + (it.type.AllDelivered ? ", every tessage of which there is delivered, so that they may be deleted instead." : ".")))
          + $"{Environment.NewLine}Map the types in the container that runs the migration, as the application's containers map them.");
   }

   ///<summary>The rewriting of stored tessages, which <paramref name="from"/> are the versions of, for a migration that verifies each with<br/>
   /// <paramref name="verifyRewrittenValue"/>: <c>ISerializedDataMigration.VerifyRewrittenValue</c>.</summary>
   internal TessageRewriting RewritingFrom(SerializedDataVersions from, VerifyRewrittenValue verifyRewrittenValue) => new(this, from, verifyRewrittenValue);

   ///<summary>The verification a migration makes of each value it rewrites: it compares <paramref name="rewritten"/> with<br/>
   /// <paramref name="stored"/>, a value of <paramref name="declaredType"/>, member by member, as <paramref name="asRead"/> reads the stored value,<br/>
   /// and fails for a member whose value was lost, naming the value by <paramref name="description"/>.</summary>
   internal delegate void VerifyRewrittenValue(string description, Type declaredType, string stored, string rewritten, IStoredJson asRead);

   ///<summary>An endpoint in the database's endpoint catalog, by its name, with its tables.</summary>
   internal sealed class EndpointInTheDatabase
   {
      internal EndpointInTheDatabase(string name, EndpointTableSet tables)
      {
         Name = name;
         Tables = tables;
      }

      internal string Name { get; }
      internal EndpointTableSet Tables { get; }
   }

   ///<summary>The types of the tessages that a table of an endpoint stores, its inbox's or its outbox's.</summary>
   internal sealed class StoredTessagesOfATable
   {
      internal StoredTessagesOfATable(EndpointInTheDatabase endpoint, string table, IReadOnlyCollection<StoredTessageType> types)
      {
         Description = $"{table} of the endpoint {endpoint.Name}";
         Types = types;
      }

      ///<summary>Such as <c>inbox of the endpoint Orders</c>.</summary>
      internal string Description { get; }

      internal IReadOnlyCollection<StoredTessageType> Types { get; }
   }

   ///<summary>A type of the tessages an inbox or an outbox stores: its interned type id, the name the interner last knew it by, and whether<br/>
   /// every tessage of it there is delivered: handled by the inbox, or received by every receiver of the outbox.</summary>
   internal sealed class StoredTessageType
   {
      internal StoredTessageType(int internedId, string? lastKnownName, bool allDelivered)
      {
         InternedId = internedId;
         LastKnownName = lastKnownName;
         AllDelivered = allDelivered;
      }

      internal int InternedId { get; }
      internal string? LastKnownName { get; }
      internal bool AllDelivered { get; }
   }

   ///<summary>Rewrites the stored tessages it is given: see <see cref="RewritingFrom"/>.</summary>
   internal sealed class TessageRewriting
   {
      readonly EndpointTessagesMigration _migration;
      readonly TessagingSerializer _asStored;
      readonly IStoredJson _asRead;
      readonly IStoredJson _asReadSkippingUnknownMembers;
      readonly VerifyRewrittenValue _verify;

      internal TessageRewriting(EndpointTessagesMigration migration, SerializedDataVersions from, VerifyRewrittenValue verify)
      {
         _migration = migration;
         _asStored = TessagingSerializer.At(from, migration._typeMap);
         _asRead = IStoredJson.At(from, migration._typeMap, Option.IsAnAbsenceOfAValue);
         _asReadSkippingUnknownMembers = IStoredJson.SkippingUnknownMembersAt(from, migration._typeMap, Option.IsAnAbsenceOfAValue);
         _verify = verify;
      }

      ///<summary>The body of the tessage <paramref name="tessageId"/> in the inbox of <paramref name="endpoint"/>, of the type interned as<br/>
      /// <paramref name="internedTypeId"/>, as the endpoint writes it, of <paramref name="body"/>, as the inbox stores it: read as the inbox reads<br/>
      /// it, and verified to have lost nothing of it.</summary>
      internal string RewriteInInbox(EndpointInTheDatabase endpoint, Guid tessageId, int internedTypeId, string body)
      {
         var type = TypeOf(internedTypeId);
         var description = $"the tessage {tessageId} in the inbox of the endpoint {endpoint.Name}";
         if(type.TransportTessageType() is TransportTessageType.ExactlyOnceTevent or TransportTessageType.BestEffortTevent)
            return Rewritten(description, type, body, _asStored.DeserializeReceivedTevent(type, body), _asReadSkippingUnknownMembers);

         var tessage = _asStored.DeserializeTessage(type, body);
         var rewritten = Rewritten(description, type, body, tessage, _asRead);
         return tessage is ScheduledTeventPublication publication ? WithItsTeventRewritten(description, publication) : rewritten;
      }

      ///<summary>The body of the tessage <paramref name="tessageId"/> in the outbox of <paramref name="endpoint"/>, of the type interned as<br/>
      /// <paramref name="internedTypeId"/>, as the endpoint writes it, of <paramref name="body"/>, as the outbox stores it: verified to have lost<br/>
      /// nothing of it.</summary>
      internal string RewriteInOutbox(EndpointInTheDatabase endpoint, Guid tessageId, int internedTypeId, string body)
      {
         var type = TypeOf(internedTypeId);
         return Rewritten($"the tessage {tessageId} in the outbox of the endpoint {endpoint.Name}", type, body, _asStored.DeserializeTessage(type, body), _asRead);
      }

      ///<summary>What the endpoint writes of <paramref name="tessage"/>, read of <paramref name="stored"/>, a <paramref name="type"/>, as<br/>
      /// <paramref name="asRead"/> reads it: verified to have lost nothing of it.</summary>
      string Rewritten(string description, Type type, string stored, ITessage tessage, IStoredJson asRead)
      {
         var rewritten = _migration._serializer.SerializeTessage(tessage);
         _verify(description, type, stored, rewritten, asRead);
         return rewritten;
      }

      ///<summary>What the endpoint writes of <paramref name="publication"/>, with the tevent it publishes rewritten as it writes it, and verified<br/>
      /// to have lost nothing of it.</summary>
      string WithItsTeventRewritten(string description, ScheduledTeventPublication publication)
      {
         var teventType = _migration._typeMap.GetId(publication.TeventTypeId).Type;
         var tevent = _asStored.DeserializeTessage(teventType, publication.SerializedTevent);
         publication.CarryTheTeventAs(Rewritten($"the tevent that {description} publishes", teventType, publication.SerializedTevent, tevent, _asRead));
         return _migration._serializer.SerializeTessage(publication);
      }

      Type TypeOf(int internedTypeId) =>
         (_migration._typeIdOfAnInternedId(internedTypeId) ?? throw new InvalidOperationException($"The type interned as {internedTypeId} is not mapped: the migration checks that every stored type is, before it rewrites anything.")).Type;
   }

   ///<summary>The holds of the endpoints' process locks, which its disposal releases, in the reverse of the order they were taken.</summary>
   sealed class ProcessLockHolds : IAsyncDisposable
   {
      readonly Stack<IAsyncDisposable> _holds = new();

      internal void Add(IAsyncDisposable hold) => _holds.Push(hold);

      public async ValueTask DisposeAsync()
      {
         while(_holds.TryPop(out var hold)) await hold.DisposeAsync().caf();
      }
   }
}
