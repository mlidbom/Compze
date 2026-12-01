using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.MySql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.Tessaging.MicrosoftSql.Wiring;
using Compze.Tessaging.MySql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Tessaging.Sqlite.Wiring;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Teventive.TeventStore.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.MySql.Wiring;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.Sqlite.Wiring;
using Compze.Tessaging.Hosting.Testing.Wiring;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Composes the storage features of a combined specification using the row's selected SQL backend.</summary>
public static class MatrixPersistenceRegistrations
{
   //review-naming: MatrixPersistenceRegistrations in the suite's matrix composition.
   extension(IComponentRegistrar @this)
   {
      ///<summary>Installs the combined suite's storage stack on the current database, supplying a table set for a standalone container.</summary>
      public IComponentRegistrar CurrentTestsConfiguredSqlLayer(string connectionStringName) =>
         TestEnv.SqlLayer.RegisterPersistence(@this.CurrentTestsDbPoolIfNotCloneContainer().TestingEndpointTables(), connectionStringName);
   }

   extension(SqlLayer @this)
   {
      internal IComponentRegistrar RegisterPersistence(IComponentRegistrar registrar, string connectionStringName) =>
         @this switch
         {
            SqlLayer.MsSql => registrar.MsSqlDomainDatabase(connectionStringName)
                                   .MsSqlDocumentDbSqlLayer()
                                   .MsSqlTessagingSqlLayer()
                                   .MsSqlTeventStoreSqlLayer(),
            SqlLayer.MySql => registrar.MySqlDomainDatabase(connectionStringName)
                                   .MySqlDocumentDbSqlLayer()
                                   .MySqlTessagingSqlLayer()
                                   .MySqlTeventStoreSqlLayer(),
            SqlLayer.PgSql => registrar.PgSqlDomainDatabase(connectionStringName)
                                   .PgSqlDocumentDbSqlLayer()
                                   .PgSqlTessagingSqlLayer()
                                   .PgSqlTeventStoreSqlLayer(),
            SqlLayer.Sqlite or SqlLayer.SqliteMemory => registrar.SqliteDomainDatabase(connectionStringName)
                                                             .SqliteDocumentDbSqlLayer()
                                                             .SqliteTessagingSqlLayer()
                                                             .SqliteTeventStoreSqlLayer(),
            _ => throw new ArgumentOutOfRangeException(nameof(@this))
         };
   }
}
