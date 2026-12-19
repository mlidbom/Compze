using System.Globalization;
using System.Transactions;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.TypeIdentifiers.Sql.MicrosoftSql._internal;
using Compze.TypeIdentifiers.Sql.Common._internal.SystemBX.TransactionsBX;
using Types = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Types;
using Strings = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Strings;
using Names = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Names;

namespace Compze.TypeIdentifiers.Interning.MicrosoftSql._private;

partial class MsSqlTypeIdInternerPersistence(IMsSqlConnectionPool databasesConnectionPool, MsSqlSqlLayerSchemaManager schemaManager, TimeProvider clock) : ITypeIdInternerPersistence
{
   ///<summary>The interner's pool of its own on the database, of at most <see cref="MaxConnectionsOfItsPool"/> connections: its probes<br/>
   /// and loads run outside any ambient transaction, and inside units of work, when a unit of work stores a type new to the database.<br/>
   /// From the pool of the units of work, a unit of work that holds a taggregate's lock and probes would wait for a connection while the<br/>
   /// units of work waiting for that lock hold every one: see <see cref="Compze.TypeIdentifiers.Sql.Common._internal.ConnectionSource{TConnection,TSettings}.ForAPoolOfItsOwn"/>.</summary>
   readonly IMsSqlConnectionPool _connectionPool = databasesConnectionPool.APoolOfItsOwn(ApplicationNameOfItsConnections, MaxConnectionsOfItsPool);

   ///<summary>The lock serializing the interner's writes across every process using the database: an application lock, held by a<br/>
   /// session from a driver pool of the lock's own, which releases it before the session goes back: see <see cref="SessionScopedLock{TConnection}"/>.</summary>
   readonly SessionScopedLock<ICompzeMsSqlConnection> _writeLock = databasesConnectionPool.ASessionScopedLock(ApplicationNameOfTheWriteLocksSessions, TakeTheWriteLock, ReleaseTheWriteLock);

   ///<summary>The name the database server shows for the connections of the interner's pool.</summary>
   const string ApplicationNameOfItsConnections = "Compze type id interner";

   ///<summary>The name the database server shows for the sessions that hold <see cref="_writeLock"/>: one of their own, so that a count of<br/>
   /// the server's sessions tells them from those of the interner's pool.</summary>
   const string ApplicationNameOfTheWriteLocksSessions = "Compze type id interner write lock";

   ///<summary>The size of the interner's pool: two connections, so that one probe needn't wait for another.</summary>
   const int MaxConnectionsOfItsPool = 2;

   readonly MsSqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly TimeProvider _clock = clock;

   ///<summary>The application-lock resource of <see cref="_writeLock"/>.</summary>
   const string LockResource = "Compze.TypeIdInterner.Write";

   public void EnsureInitialized() => _schemaManager.EnsureSchemaInitialized();

   public InternerSnapshot LoadAll() => TransactionScopeBX.Execute(() => _connectionPool.UseConnection(LoadAll), TransactionScopeOption.Suppress);

   static InternerSnapshot LoadAll(ICompzeMsSqlConnection connection)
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
      _connectionPool.UseConnection(connection => FindBySpelling(connection, spelling)), TransactionScopeOption.Suppress);

   /// <summary>Compares <paramref name="spelling"/> exactly, including on older tables with the database default collation.<br/>
   /// Checking the byte length also distinguishes trailing spaces that the collation pads during comparison.</summary>
   static int? FindBySpelling(ICompzeMsSqlConnection connection, string spelling) => connection.UseCommand(command =>
      NullableInt(command.SetCommandText($"""
                                         SELECT TOP 1 {Strings.TypeId} FROM {Strings.TableName}
                                         WHERE {Strings.TypeString} COLLATE {SpellingCollation} = @{Strings.TypeString}
                                           AND DATALENGTH({Strings.TypeString}) = DATALENGTH(@{Strings.TypeString})
                                         """)
                         .AddNVarcharMaxParameter(Strings.TypeString, spelling)
                         .ExecuteScalar()));

   static int? NullableInt(object? scalar) => scalar is null or DBNull ? null : Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
   static int NonNullInt(object? scalar) => Convert.ToInt32(scalar, CultureInfo.InvariantCulture);

   public T MutateUnderWriteLock<T>(Func<IInternerWriteSession, T> work) => _writeLock.Holding(session => work(new WriteSession(session, _clock)));

   static void TakeTheWriteLock(ICompzeMsSqlConnection session) => session.UseCommand(command =>
      command.SetCommandText("""
                             DECLARE @result int;
                             EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session';
                             IF @result < 0 THROW 51000, 'Could not acquire the Compze type id interner write lock.', 1;
                             """)
             .AddNVarcharParameter("resource", 255, LockResource)
             .ExecuteNonQuery());

   static void ReleaseTheWriteLock(ICompzeMsSqlConnection session) => session.UseCommand(command =>
      command.SetCommandText("EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';")
             .AddNVarcharParameter("resource", 255, LockResource)
             .ExecuteNonQuery());

   sealed class WriteSession(ICompzeMsSqlConnection connection, TimeProvider clock) : IInternerWriteSession
   {
      readonly ICompzeMsSqlConnection _connection = connection;
      readonly TimeProvider _clock = clock;

      public InternerSnapshot LoadAll() => MsSqlTypeIdInternerPersistence.LoadAll(_connection);

      public int? FindBySpelling(string spelling) => MsSqlTypeIdInternerPersistence.FindBySpelling(_connection, spelling);

      public string? CurrentNameOf(int typeId) => _connection.UseCommand(command =>
         command.SetCommandText($"SELECT {Types.CurrentName} FROM {Types.TableName} WHERE {Types.Id} = @{Types.Id}")
                .AddParameter(Types.Id, typeId)
                .ExecuteScalar() as string);

      public int InsertType(string fullyQualifiedName, string spelling) => _connection.UseCommand(command =>
         NonNullInt(command.SetCommandText($"""
                                            INSERT INTO {Types.TableName} ({Types.CurrentName}) VALUES (@{Types.CurrentName});
                                            DECLARE @newId int = CAST(SCOPE_IDENTITY() AS int);
                                            INSERT INTO {Strings.TableName} ({Strings.TypeString}, {Strings.TypeId}, {Strings.FirstSeenUtc}) VALUES (@{Strings.TypeString}, @newId, @{Strings.FirstSeenUtc});
                                            INSERT INTO {Names.TableName} ({Names.TypeId}, {Names.Seq}, {Names.FullyQualifiedName}, {Names.FirstSeenUtc}) VALUES (@newId, 1, @{Types.CurrentName}, @{Strings.FirstSeenUtc});
                                            SELECT @newId;
                                            """)
                           .AddNVarcharMaxParameter(Types.CurrentName, fullyQualifiedName)
                           .AddNVarcharMaxParameter(Strings.TypeString, spelling)
                           .AddDateTime2Parameter(Strings.FirstSeenUtc, _clock.GetUtcNow().UtcDateTime)
                           .ExecuteScalar()));

      public void AddSpelling(int typeId, string spelling) => _connection.UseCommand(command =>
         command.SetCommandText($"INSERT INTO {Strings.TableName} ({Strings.TypeString}, {Strings.TypeId}, {Strings.FirstSeenUtc}) VALUES (@{Strings.TypeString}, @{Strings.TypeId}, @{Strings.FirstSeenUtc})")
                .AddNVarcharMaxParameter(Strings.TypeString, spelling)
                .AddParameter(Strings.TypeId, typeId)
                .AddDateTime2Parameter(Strings.FirstSeenUtc, _clock.GetUtcNow().UtcDateTime)
                .ExecuteNonQuery());

      public void RecordName(int typeId, string fullyQualifiedName) => _connection.UseCommand(command =>
         command.SetCommandText($"""
                                 DECLARE @nextSeq int = (SELECT COALESCE(MAX({Names.Seq}), 0) + 1 FROM {Names.TableName} WHERE {Names.TypeId} = @{Names.TypeId});
                                 INSERT INTO {Names.TableName} ({Names.TypeId}, {Names.Seq}, {Names.FullyQualifiedName}, {Names.FirstSeenUtc}) VALUES (@{Names.TypeId}, @nextSeq, @{Names.FullyQualifiedName}, @{Names.FirstSeenUtc});
                                 UPDATE {Types.TableName} SET {Types.CurrentName} = @{Names.FullyQualifiedName} WHERE {Types.Id} = @{Names.TypeId};
                                 """)
                .AddParameter(Names.TypeId, typeId)
                .AddNVarcharMaxParameter(Names.FullyQualifiedName, fullyQualifiedName)
                .AddDateTime2Parameter(Names.FirstSeenUtc, _clock.GetUtcNow().UtcDateTime)
                .ExecuteNonQuery());
   }
}
