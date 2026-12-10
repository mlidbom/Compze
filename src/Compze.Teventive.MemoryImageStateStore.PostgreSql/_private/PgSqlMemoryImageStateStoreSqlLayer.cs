using System.Data.Common;
using Npgsql;
using NpgsqlTypes;
using Compze.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.PostgreSql._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Threading;
using Compze.Threading.Tasks;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

///<summary>A memory image state store's tables in PostgreSQL.</summary>
///<remarks>Each command holds one statement. Npgsql 9 sends the second and later statements of a synchronous command from the thread<br/>
/// pool, and flushes the whole command only then, while the calling thread waits for the answer: with every pool thread busy, as<br/>
/// under many units of work at once, the server receives nothing until a pool thread comes free, and the command waits for seconds,<br/>
/// as long as the units of work's own 30-second timeouts. Found by the specification of units of work adding cards to one deck from<br/>
/// many threads at once (2026-11-24).</remarks>
partial class PgSqlMemoryImageStateStoreSqlLayer : IMemoryImageStateStoreSqlLayer
{
   readonly IPgSqlConnectionPool _connectionPool;

   ///<summary>The pool of its own on the database that the reads of a load run on, of one connection, the load's transaction's: see<br/>
   /// <see cref="IMemoryImageStateStoreSqlLayer"/>.</summary>
   readonly IPgSqlConnectionPool _loadsConnectionPool;

   readonly PgSqlSqlLayerSchemaManager _schemaManager;
   readonly IDatabaseProcessLocks _processLocks;

   internal PgSqlMemoryImageStateStoreSqlLayer(IPgSqlConnectionPool connectionPool, PgSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks)
   {
      _connectionPool = connectionPool;
      _loadsConnectionPool = connectionPool.APoolOfItsOwn(IMemoryImageStateStoreSqlLayer.ApplicationNameOfTheLoadsConnections, maxPoolSize: 1);
      _schemaManager = schemaManager;
      _processLocks = processLocks;
   }

   public IDisposable? TryTakeTablesLock(string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<long> onGenerationTaken) =>
      _processLocks.TryTake(Schema.TablesLock, purpose, waitTimeout, onLostWhileHeld, session => onGenerationTaken(TakeOwnership(session)));

   public Task<bool> TryRunHoldingTheTablesLockAsync(string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> batch, CancellationToken cancellationToken) =>
      _processLocks.TryRunHoldingAsync(Schema.TablesLock, purpose, waitTimeout, async session =>
      {
         await TakeOwnershipAsync(session).caf();
         await batch(session).caf();
      }, cancellationToken);

   const string AdmissionLockKey = "hashtextextended('Compze.MemoryImageStateStore.Write', 0)";

   ///<summary>The sequence is visible even to a transaction whose snapshot predates handover. The exclusive lock orders the advance
   /// after every admitted write, and the same session holds the tables' process lock while it advances the generation.</summary>
   static long TakeOwnership(DbConnection session)
   {
      using var command = TakeOwnershipCommand(session);
      return (long)command.ExecuteScalar()!;
   }

   ///<summary><see cref="TakeOwnership"/>, holding no thread while it waits for the admitted writes.</summary>
   static async Task TakeOwnershipAsync(DbConnection session)
   {
      var command = TakeOwnershipCommand(session);
      await using(command.caf()) await command.ExecuteScalarAsync().caf();
   }

   static DbCommand TakeOwnershipCommand(DbConnection session) =>
      session.CreateCommand().SetCommandText($"SELECT nextval('{Schema.Ownership}') FROM pg_advisory_xact_lock({AdmissionLockKey})");

   public string? TablesLockHolder() => _processLocks.HolderOf(Schema.TablesLock);

   public Task<string?> TablesLockHolderAsync() => _processLocks.HolderOfAsync(Schema.TablesLock);

   public void ReadAll(IReadOnlyList<string> classNames, Action<TaggregateRow> eachRow)
   {
      WaitForOutstandingWritesAndKeepTheRowsFromChanging();
      _loadsConnectionPool.UseCommand(command =>
      {
         command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.ClassName} = ANY(@ClassNames);")
                .Parameters.AddWithValue("ClassNames", classNames.ToArray()); //A string array, which Npgsql sends as text[].
         ReadEachRow(command, eachRow);
      });
   }

   public IReadOnlyList<ListedRow> ListAll(IReadOnlyList<string> classNames)
   {
      WaitForOutstandingWritesAndKeepTheRowsFromChanging();
      return _loadsConnectionPool.UseCommand(command =>
      {
         command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.ClassName} = ANY(@ClassNames);")
                .Parameters.AddWithValue("ClassNames", classNames.ToArray());
         return command.ExecuteReaderAndSelect(reader => new ListedRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), new SnapshotHash(reader.GetFieldValue<byte[]>(2))));
      });
   }

   public void ReadRows(IReadOnlyCollection<EntityId> ids, Action<TaggregateRow> eachRow) =>
      _loadsConnectionPool.UseCommand(command =>
      {
         command.SetCommandText($"SELECT {Schema.Id}, {Schema.ClassName}, {Schema.Snapshot}, {Schema.SnapshotHash} FROM {Schema.TaggregateTable} WHERE {Schema.Id} = ANY(@Ids);")
                .Parameters.AddWithValue("Ids", ids.Select(it => it.Value).ToArray()); //A Guid array, which Npgsql sends as uuid[].
         ReadEachRow(command, eachRow);
      });

   ///<summary>Creates the schema at the first use, then locks the table against writes until the transaction ends.</summary>
   ///<remarks>A SELECT in PostgreSQL can miss even an inserted row while its COMMIT is still resolving. Wait first, then take the SELECT's snapshot.</remarks>
   void WaitForOutstandingWritesAndKeepTheRowsFromChanging()
   {
      _schemaManager.EnsureSchemaInitialized();
      _loadsConnectionPool.ExecuteNonQuery($"LOCK TABLE {Schema.TaggregateTable} IN SHARE MODE");
   }

   ///<summary>Hands <paramref name="eachRow"/> each row of <paramref name="command"/>'s result as it is read: its id, class name, snapshot and hash.</summary>
   ///<remarks>Through <see cref="DbCommand.ExecuteReader()"/>, which Compze.Sql.PostgreSql's command overrides to refuse a command of more than<br/>
   /// one statement, not <see cref="NpgsqlCommand.ExecuteReader(System.Data.CommandBehavior)"/>, which it can't override.</remarks>
   static void ReadEachRow(DbCommand command, Action<TaggregateRow> eachRow)
   {
      using var reader = command.ExecuteReader();
      while(reader.Read()) eachRow(new TaggregateRow(new EntityId(reader.GetGuid(0)), reader.GetString(1), reader.GetString(2), new SnapshotHash(reader.GetFieldValue<byte[]>(3))));
   }

   public void Write(long ownershipGeneration, IReadOnlyList<TaggregateRowToSave> saved, IReadOnlyList<EntityId> deleted) =>
      _connectionPool.UseConnection(connection =>
      {
         long? generationToAdmit = ownershipGeneration;
         foreach(var row in saved) WriteRow(row.Id, row);
         foreach(var id in deleted) WriteRow(id, null);
         if(generationToAdmit.HasValue) WriteRow(null, null);

         void WriteRow(EntityId? id, TaggregateRowToSave? row)
         {
            connection.UseCommand(command => command.SetCommandText("SELECT WriteMemoryImageRow(@generation, @id, @class, @snapshot)")
                                                    .AddNullableParameter("generation", NpgsqlDbType.Bigint, generationToAdmit)
                                                    .AddNullableParameter("id", NpgsqlDbType.Uuid, id?.Value)
                                                    .AddNullableParameter("class", NpgsqlDbType.Text, row?.ClassName)
                                                    .AddNullableParameter("snapshot", NpgsqlDbType.Text, row?.Snapshot)
                                                    .ExecuteNonQuery());
            generationToAdmit = null;
         }
      });
}
