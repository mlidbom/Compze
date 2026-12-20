using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.Taggregates;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>What a migration of a domain database's serialized data does with a memory image state store's tables, which each database<br/>
/// engine's migrator of the store runs in the engine's SQL: holds the tables, as a memory image does, checks that the type map has every<br/>
/// row's taggregate class, and rewrites each row's snapshot, as the snapshot type of the row's class.</summary>
///<remarks>A row's snapshot is read at the versions the database is at, and written by the store's own serializer of snapshots, at the<br/>
/// versions the build declares. A memory image's load cache then holds a stale snapshot of no row: the database computes each row's hash<br/>
/// of its snapshot as it writes it, and the cache reads again a row whose hash differs from the one it stored.</remarks>
sealed class TaggregateTablesMigration
{
   //todo:compze: ISerializedDataMigration has each store's migrator write its own loop over a table's rows in batches by its key, in each
   //   database engine's migrator of each store. A method of it that runs those batches, given how to read the rows after a key, would
   //   leave each migrator only its SQL. Once it lands, replace the loops in the three migrators of the store.

   ///<summary>The store, as the messages of a migration name it.</summary>
   internal const string StoreName = "the memory image state store";

   ///<summary>How many rows a batch of a migration rewrites at most: see <c>ISerializedDataMigration.ExecuteBatchAsync</c>.</summary>
   internal const int RowsPerBatch = 1000;

   const string Purpose = "migrating the serialized data of the domain database";

   readonly IMemoryImageStateStoreSqlLayer _sqlLayer;
   readonly ITypeMap _typeMap;
   readonly TaggregateSnapshotSerializer _serializer;

   internal TaggregateTablesMigration(IMemoryImageStateStoreSqlLayer sqlLayer, ITypeMap typeMap)
   {
      _sqlLayer = sqlLayer;
      _typeMap = typeMap;
      _serializer = new TaggregateSnapshotSerializer(typeMap);
   }

   ///<summary>Takes the tables' lock, as a memory image does as it first loads them, and returns the hold, whose disposal releases it. Takes it<br/>
   /// at once, or fails, naming who holds it: a memory image that runs, or a batch that holds the tables.</summary>
   ///<remarks>Taking it advances the tables' ownership generation, so that a memory image whose session holding them died writes them no more.<br/>
   /// Should the migration's own session holding the lock die, a memory image that starts meanwhile is refused all the same: the domain<br/>
   /// database is marked as being migrated, and no container uses a marked database.</remarks>
   internal async Task<IAsyncDisposable> TakeExclusiveUseAsync() =>
      _sqlLayer.TryTakeTablesLock(Purpose, WaitTimeout.Zero, onLostWhileHeld: _ => {}, onGenerationTaken: _ => {})
   ?? throw new InvalidOperationException(
         $"The memory image state store stored in the tables of the domain database {await _sqlLayer.TheDatabaseAsync().caf()} is in use, so the migration of the "
       + $"database's serialized data rewrote nothing: its lock is held {StorageHeldByAnother.AsRecorded(await _sqlLayer.TablesLockHolderAsync().caf())}. "
       + "Stop every process that uses the database, and run the migration again.");

   ///<summary>Fails if the type map has no type of one of <paramref name="storedTypeIds"/>, the <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>s<br/>
   /// of the taggregate classes the rows hold, with a message that names those it has none of.</summary>
   internal void AssertTheClassesOfTheRowsAreMapped(IReadOnlyCollection<string> storedTypeIds)
   {
      var unmapped = storedTypeIds.Where(typeId => !_typeMap.TryGetId(typeId, out _)).ToList();
      if(unmapped.Count > 0)
         throw new InvalidOperationException(
            $"The memory image state store has rows of taggregate classes whose TypeId the type map doesn't map: {string.Join(", ", unmapped.Select(it => $"\"{it}\""))}. "
          + "The migration of the domain database's serialized data rewrote nothing. Map the classes in the container that runs the migration, as the application's containers map them.");
   }

   ///<summary>The rewriting of the rows' snapshots, which <paramref name="from"/> are the versions of, for a migration that verifies each with<br/>
   /// <paramref name="verifyRewrittenValue"/>: <c>ISerializedDataMigration.VerifyRewrittenValue</c>.</summary>
   internal RowRewriting RewritingFrom(SerializedDataVersions from, VerifyRewrittenValue verifyRewrittenValue) => new(this, from, verifyRewrittenValue);

   ///<summary>The verification a migration makes of each value it rewrites: it compares <paramref name="rewritten"/> with<br/>
   /// <paramref name="stored"/>, a value of <paramref name="declaredType"/>, member by member, as <paramref name="asRead"/> reads the stored value,<br/>
   /// and fails for a member whose value was lost, naming the value by <paramref name="description"/>.</summary>
   internal delegate void VerifyRewrittenValue(string description, Type declaredType, string stored, string rewritten, IStoredJson asRead);

   ///<summary>Rewrites the snapshot of each row it is given: see <see cref="RewritingFrom"/>.</summary>
   internal sealed class RowRewriting
   {
      readonly TaggregateTablesMigration _tables;
      readonly TaggregateSnapshotSerializer _asStored;
      readonly IStoredJson _asRead;
      readonly VerifyRewrittenValue _verify;
      readonly Dictionary<string, Type> _snapshotTypeByTypeId = new(StringComparer.Ordinal);

      internal RowRewriting(TaggregateTablesMigration tables, SerializedDataVersions from, VerifyRewrittenValue verify)
      {
         _tables = tables;
         _asStored = TaggregateSnapshotSerializer.At(from, tables._typeMap);
         _asRead = IStoredJson.At(from, tables._typeMap, Option.IsAnAbsenceOfAValue);
         _verify = verify;
      }

      ///<summary>The snapshot of the taggregate <paramref name="id"/>, of the class whose TypeId is <paramref name="typeId"/>, as the store writes<br/>
      /// it, of <paramref name="snapshot"/>, as its row stores it: verified to have lost nothing of it.</summary>
      internal string Rewrite(Guid id, string typeId, string snapshot)
      {
         var snapshotType = SnapshotTypeOf(typeId);
         var read = _asStored.Deserialize(snapshotType, snapshot);
         State.Assert(read is not null, $"The row of the taggregate {id} stores the snapshot null.");
         var rewritten = _tables._serializer.Serialize(read!, snapshotType);
         _verify($"the snapshot of the taggregate {id}", snapshotType, snapshot, rewritten, _asRead);
         return rewritten;
      }

      ///<summary>The snapshot type of the taggregate class whose TypeId is <paramref name="typeId"/>: the TSnapshot of its<br/>
      /// <see cref="ISnapshotable{TSelf,TSnapshot}"/>.</summary>
      Type SnapshotTypeOf(string typeId)
      {
         if(!_snapshotTypeByTypeId.TryGetValue(typeId, out var snapshotType))
            _snapshotTypeByTypeId.Add(typeId, snapshotType = SnapshotTypeOf(_tables._typeMap.GetId(typeId).Type));
         return snapshotType;

         static Type SnapshotTypeOf(Type taggregateClass) =>
            taggregateClass.GetInterfaces().SingleOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ISnapshotable<,>) && it.GenericTypeArguments[0] == taggregateClass)
                          ?.GenericTypeArguments[1]
         ?? throw new InvalidOperationException($"The memory image state store has rows of {taggregateClass.FullName}, which is no {typeof(ISnapshotable<,>).Name}<{taggregateClass.Name}, TSnapshot>: a store stores only such classes.");
      }
   }
}
