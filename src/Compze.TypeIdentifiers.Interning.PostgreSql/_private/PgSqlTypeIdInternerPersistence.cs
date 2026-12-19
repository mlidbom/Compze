using System.Globalization;
using System.Transactions;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.TypeIdentifiers.Sql.PostgreSql._internal;
using Compze.TypeIdentifiers.Sql.Common._internal.SystemBX.TransactionsBX;
using Types = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Types;
using Strings = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Strings;
using Names = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Names;

namespace Compze.TypeIdentifiers.Interning.PostgreSql._private;

partial class PgSqlTypeIdInternerPersistence(IPgSqlConnectionPool databasesConnectionPool, PgSqlSqlLayerSchemaManager schemaManager, TimeProvider clock) : ITypeIdInternerPersistence
{
   ///<summary>The interner's pool of its own on the database, of at most <see cref="MaxConnectionsOfItsPool"/> connections: its probes<br/>
   /// and loads run outside any ambient transaction, and inside units of work, when a unit of work stores a type new to the database.<br/>
   /// From the pool of the units of work, a unit of work that holds a taggregate's lock and probes would wait for a connection while the<br/>
   /// units of work waiting for that lock hold every one: see <see cref="Compze.TypeIdentifiers.Sql.Common._internal.ConnectionSource{TConnection,TSettings}.ForAPoolOfItsOwn"/>.</summary>
   readonly IPgSqlConnectionPool _connectionPool = databasesConnectionPool.APoolOfItsOwn(ApplicationNameOfItsConnections, MaxConnectionsOfItsPool);

   ///<summary>The lock serializing the interner's writes across every process using the database: an advisory lock, held by a session<br/>
   /// from a driver pool of the lock's own, which releases it before the session goes back: see <see cref="SessionScopedLock{TConnection}"/>.</summary>
   readonly SessionScopedLock<ICompzeNpgsqlConnection> _writeLock = databasesConnectionPool.ASessionScopedLock(ApplicationNameOfTheWriteLocksSessions, TakeTheWriteLock, ReleaseTheWriteLock);

   ///<summary>The name the database server shows for the connections of the interner's pool.</summary>
   const string ApplicationNameOfItsConnections = "Compze type id interner";

   ///<summary>The name the database server shows for the sessions that hold <see cref="_writeLock"/>: one of their own, so that a count of<br/>
   /// the server's sessions tells them from those of the interner's pool.</summary>
   const string ApplicationNameOfTheWriteLocksSessions = "Compze type id interner write lock";

   ///<summary>The size of the interner's pool: two connections, so that one probe needn't wait for another.</summary>
   const int MaxConnectionsOfItsPool = 2;

   readonly PgSqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly TimeProvider _clock = clock;

   ///<summary>The text whose hash is the key of <see cref="_writeLock"/>.</summary>
   const string LockResource = "Compze.TypeIdInterner.Write";

   public void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();

   public InternerSnapshot LoadAll() => TransactionScopeBX.Execute(() => _connectionPool.UseConnection(LoadAll), TransactionScopeOption.Suppress);

   static InternerSnapshot LoadAll(ICompzeNpgsqlConnection connection)
   {
      var types = connection.ReadRows(command =>
         command.SetCommandText($"SELECT {Types.Id}, {Types.CurrentName} FROM {Types.TableName}"),
                                      reader => (reader.GetInt32(0), reader.GetString(1)));

      var spellings = connection.ReadRows(command =>
         command.SetCommandText($"SELECT {Strings.TypeId}, {Strings.TypeString} FROM {Strings.TableName}"),
                                          reader => (reader.GetInt32(0), reader.GetString(1)));

      return new InternerSnapshot(types, spellings);
   }

   public int? FindIdBySpelling(string spelling) => TransactionScopeBX.Execute(() =>
      _connectionPool.UseCommand(command =>
         NullableInt(command.SetCommandText($"SELECT {Strings.TypeId} FROM {Strings.TableName} WHERE {Strings.TypeString} = @{Strings.TypeString} LIMIT 1")
                            .AddMediumTextParameter(Strings.TypeString, spelling)
                            .ExecuteScalar())), TransactionScopeOption.Suppress);

   static int? NullableInt(object? scalar) => scalar is null or DBNull ? null : Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
   static int NonNullInt(object? scalar) => Convert.ToInt32(scalar, CultureInfo.InvariantCulture);

   public T MutateUnderWriteLock<T>(Func<IInternerWriteSession, T> work) => _writeLock.Holding(session => work(new WriteSession(session, _clock)));

   static void TakeTheWriteLock(ICompzeNpgsqlConnection session) => session.UseCommand(command =>
      command.SetCommandText("SELECT pg_advisory_lock(hashtext(@resource)::bigint)")
             .AddMediumTextParameter("resource", LockResource)
             .ExecuteNonQuery());

   static void ReleaseTheWriteLock(ICompzeNpgsqlConnection session) => session.UseCommand(command =>
      command.SetCommandText("SELECT pg_advisory_unlock(hashtext(@resource)::bigint)")
             .AddMediumTextParameter("resource", LockResource)
             .ExecuteNonQuery());

   sealed class WriteSession(ICompzeNpgsqlConnection connection, TimeProvider clock) : IInternerWriteSession
   {
      readonly ICompzeNpgsqlConnection _connection = connection;
      readonly TimeProvider _clock = clock;

      public InternerSnapshot LoadAll() => PgSqlTypeIdInternerPersistence.LoadAll(_connection);

      public int? FindBySpelling(string spelling) => _connection.UseCommand(command =>
         NullableInt(command.SetCommandText($"SELECT {Strings.TypeId} FROM {Strings.TableName} WHERE {Strings.TypeString} = @{Strings.TypeString} LIMIT 1")
                            .AddMediumTextParameter(Strings.TypeString, spelling)
                            .ExecuteScalar()));

      public string? CurrentNameOf(int typeId) => _connection.UseCommand(command =>
         command.SetCommandText($"SELECT {Types.CurrentName} FROM {Types.TableName} WHERE {Types.Id} = @{Types.Id}")
                .AddParameter(Types.Id, typeId)
                .ExecuteScalar() as string);

      public int InsertType(string fullyQualifiedName, string spelling)
      {
         var now = _clock.GetUtcNow().UtcDateTime;
         var id = _connection.UseCommand(command =>
            NonNullInt(command.SetCommandText($"INSERT INTO {Types.TableName} ({Types.CurrentName}) VALUES (@{Types.CurrentName}) RETURNING {Types.Id}")
                              .AddMediumTextParameter(Types.CurrentName, fullyQualifiedName)
                              .ExecuteScalar()));

         _connection.UseCommand(command =>
            command.SetCommandText($"INSERT INTO {Strings.TableName} ({Strings.TypeString}, {Strings.TypeId}, {Strings.FirstSeenUtc}) VALUES (@{Strings.TypeString}, @{Strings.TypeId}, @{Strings.FirstSeenUtc})")
                   .AddMediumTextParameter(Strings.TypeString, spelling)
                   .AddParameter(Strings.TypeId, id)
                   .AddTimestampWithTimeZone(Strings.FirstSeenUtc, now)
                   .ExecuteNonQuery());

         _connection.UseCommand(command =>
            command.SetCommandText($"INSERT INTO {Names.TableName} ({Names.TypeId}, {Names.Seq}, {Names.FullyQualifiedName}, {Names.FirstSeenUtc}) VALUES (@{Names.TypeId}, 1, @{Names.FullyQualifiedName}, @{Names.FirstSeenUtc})")
                   .AddParameter(Names.TypeId, id)
                   .AddMediumTextParameter(Names.FullyQualifiedName, fullyQualifiedName)
                   .AddTimestampWithTimeZone(Names.FirstSeenUtc, now)
                   .ExecuteNonQuery());

         return id;
      }

      public void AddSpelling(int typeId, string spelling) => _connection.UseCommand(command =>
         command.SetCommandText($"INSERT INTO {Strings.TableName} ({Strings.TypeString}, {Strings.TypeId}, {Strings.FirstSeenUtc}) VALUES (@{Strings.TypeString}, @{Strings.TypeId}, @{Strings.FirstSeenUtc})")
                .AddMediumTextParameter(Strings.TypeString, spelling)
                .AddParameter(Strings.TypeId, typeId)
                .AddTimestampWithTimeZone(Strings.FirstSeenUtc, _clock.GetUtcNow().UtcDateTime)
                .ExecuteNonQuery());

      public void RecordName(int typeId, string fullyQualifiedName)
      {
         var now = _clock.GetUtcNow().UtcDateTime;
         _connection.UseCommand(command =>
            command.SetCommandText($"INSERT INTO {Names.TableName} ({Names.TypeId}, {Names.Seq}, {Names.FullyQualifiedName}, {Names.FirstSeenUtc}) SELECT @{Names.TypeId}, COALESCE(MAX({Names.Seq}), 0) + 1, @{Names.FullyQualifiedName}, @{Names.FirstSeenUtc} FROM {Names.TableName} WHERE {Names.TypeId} = @{Names.TypeId}")
                   .AddParameter(Names.TypeId, typeId)
                   .AddMediumTextParameter(Names.FullyQualifiedName, fullyQualifiedName)
                   .AddTimestampWithTimeZone(Names.FirstSeenUtc, now)
                   .ExecuteNonQuery());

         _connection.UseCommand(command =>
            command.SetCommandText($"UPDATE {Types.TableName} SET {Types.CurrentName} = @{Types.CurrentName} WHERE {Types.Id} = @{Types.Id}")
                   .AddMediumTextParameter(Types.CurrentName, fullyQualifiedName)
                   .AddParameter(Types.Id, typeId)
                   .ExecuteNonQuery());
      }
   }
}
