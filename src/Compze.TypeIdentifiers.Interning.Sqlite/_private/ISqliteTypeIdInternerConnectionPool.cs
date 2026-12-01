using Compze.Sql.Sqlite._internal;

namespace Compze.TypeIdentifiers.Interning.Sqlite._private;

///<summary>The connection pool for the type-id interner's <em>own</em> database: an auxiliary database of the SQLite domain database<br/>
/// (see <see cref="Compze.Sql.Sqlite.Wiring.SqliteDomainDatabaseRegistrar"/>), separate from the one that holds the domain's data.</summary>
///<remarks>SQLite allows only one writer per database and does not tolerate a second connection writing the same database<br/>
/// while a transaction holds its write lock. Interning a type-id is reference-data bookkeeping that is deliberately<br/>
/// <em>not</em> part of a domain change's transaction (the other engines already commit it independently), so on<br/>
/// SQLite it is given its own database and the interner never opens a second connection to the domain database.</remarks>
///<remarks>This is its own type for one reason: the container resolves components by service type and cannot hold two<br/>
/// registrations of the same type, so the interner pool needs a type distinct from the domain database's<br/>
/// <see cref="ISqliteConnectionPool"/> to coexist with it. It adds no members: it is the domain database pool's behaviour<br/>
/// pointed at a different database.</remarks>
interface ISqliteTypeIdInternerConnectionPool : ISqliteConnectionPool
{
   ///<summary>The name of the interner's auxiliary database, which the domain database derives its location from:<br/>
   /// Accounts.TypeIdInterner.sqlite beside Accounts.sqlite, or the connection string named Accounts.TypeIdInterner.</summary>
   const string AuxiliaryDatabaseName = "TypeIdInterner";

   ///<summary>The domain database pool's <see cref="ISqliteConnectionPool.SqliteConnectionPool"/> behaviour, tagged as the interner's<br/>
   /// pool so the container can hold both. Construct it for the interner database reached through<br/>
   /// <paramref name="getConnectionString"/>.</summary>
   public sealed class Pool(Func<string> getConnectionString) : SqliteConnectionPool(getConnectionString), ISqliteTypeIdInternerConnectionPool;
}
