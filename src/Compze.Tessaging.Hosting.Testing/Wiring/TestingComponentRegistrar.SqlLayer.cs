using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.MySql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Tessaging.MicrosoftSql.Wiring;
using Compze.Tessaging.MySql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Tessaging.Sqlite.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Internals.SystemCE;
using Compze.Internals.Testing;
using Compze.Teventive.TeventStore.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.MySql.Wiring;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.Sqlite.Wiring;

namespace Compze.Tessaging.Hosting.Testing.Wiring;

public static class TestingComponentRegistrarSqlLayer
{
   ///<summary>
   /// Registers, for the SQL backend the current test runs against, the persistence the Tessaging vertical's
   /// storage stack uses: the type-id interner, the document db, the tessaging inbox/outbox, and the tevent store —
   /// including one schema manager that creates all of their schemas.
   ///</summary>
   public static IComponentRegistrar CurrentTestsConfiguredSqlLayer(this IComponentRegistrar register, string connectionStringName)
   {
      return register.TestingEndpointTables().CastTo<TestingComponentRegistrar>()
                     .CurrentTestsConfiguredSqlLayer(connectionStringName);
   }

   ///<summary>Gives the inbox, outbox and peer registry a table set when composing their SQL layers in a standalone test
   /// container. An endpoint already declares its own table set.</summary>
   public static IComponentRegistrar TestingEndpointTables(this IComponentRegistrar registrar)
   {
      //review-naming: TestingEndpointTables supplies the tables that a standalone test container's endpoint would declare.
      if(!registrar.IsRegistered<EndpointTableSet>())
         registrar.Register(Singleton.For<EndpointTableSet>().Instance(EndpointTableSet.For(new EndpointConfiguration("TestingContainer", EndpointId.New()))));
      return registrar;
   }

   static IComponentRegistrar CurrentTestsConfiguredSqlLayer(this TestingComponentRegistrar @this, string connectionStringName) =>
      TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => @this.MsSqlDomainDatabase(connectionStringName)
                                .MsSqlDocumentDbSqlLayer()
                                .MsSqlTessagingSqlLayer()
                                .MsSqlTeventStoreSqlLayer(),
         SqlLayer.MySql => @this.MySqlDomainDatabase(connectionStringName)
                                .MySqlDocumentDbSqlLayer()
                                .MySqlTessagingSqlLayer()
                                .MySqlTeventStoreSqlLayer(),
         SqlLayer.PgSql => @this.PgSqlDomainDatabase(connectionStringName)
                                .PgSqlDocumentDbSqlLayer()
                                .PgSqlTessagingSqlLayer()
                                .PgSqlTeventStoreSqlLayer(),
         SqlLayer.Sqlite or SqlLayer.SqliteMemory => @this.SqliteDomainDatabase(connectionStringName)
                                                          .SqliteDocumentDbSqlLayer()
                                                          .SqliteTessagingSqlLayer()
                                                          .SqliteTeventStoreSqlLayer(),
         _ => throw new ArgumentOutOfRangeException()
      };
}
