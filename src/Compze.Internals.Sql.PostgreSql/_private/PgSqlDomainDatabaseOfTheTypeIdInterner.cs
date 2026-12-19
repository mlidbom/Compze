using Compze.Sql.PostgreSql.Connections;
using Compze.Sql.PostgreSql.Schema;
using Compze.TypeIdentifiers.Interning.PostgreSql;
using Npgsql;

namespace Compze.Sql.PostgreSql._private;

///<summary>The endpoint's domain database as the type-id interner's database: it opens the interner's connections from the source of the<br/>
/// database's own, with the interner's settings, so that the interner reaches whichever database the declaration gave the endpoint,<br/>
/// a test database pool's included.</summary>
///<remarks>The database's schema, which holds the interner's tables, is created before the interner's first connection opens: a test<br/>
/// database pool sets a database up with the schema declared as the first connection to it reserves it.</remarks>
sealed class PgSqlDomainDatabaseOfTheTypeIdInterner : IPgSqlTypeIdInternerDatabase
{
   readonly IPgSqlConnectionPool _domainDatabase;
   readonly PgSqlSqlLayerSchemaManager _schemaManager;

   internal PgSqlDomainDatabaseOfTheTypeIdInterner(IPgSqlConnectionPool domainDatabase, PgSqlSqlLayerSchemaManager schemaManager)
   {
      _domainDatabase = domainDatabase;
      _schemaManager = schemaManager;
   }

   public NpgsqlConnection OpenConnection(Action<NpgsqlConnectionStringBuilder> itsSettings)
   {
      _schemaManager.EnsureSchemaInitialized();
      return _domainDatabase.ConnectionSource.WithConnectionSettings(itsSettings).Open();
   }
}
