using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.MySql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.Tessaging.MicrosoftSql.Wiring;
using Compze.Tessaging.MySql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Teventive.TeventStore.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.MySql.Wiring;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;
using System.Diagnostics;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Composes the storage features of a combined specification using the row's selected SQL backend.</summary>
public static class MatrixPersistenceRegistrations
{
   //review-naming: MatrixPersistenceRegistrations in the suite's matrix composition.
   extension(IComponentRegistrar @this)
   {
      ///<summary>Installs the document db and tevent store layers for a container exercising storage outside an endpoint.</summary>
      public IComponentRegistrar CurrentTestsStandaloneStorage(string connectionStringName)
      {
         var layer = TestEnv.SqlLayer;
         return layer.RegisterStandaloneLayers(layer.DeclareDatabase(@this.CurrentTestsDbPoolIfNotCloneContainer(), connectionStringName));
      }

      ///<summary>Installs the document db and tevent store layers for a container exercising storage outside an endpoint, on a domain database<br/>
      /// declared with its name and its connection string.</summary>
      public IComponentRegistrar CurrentTestsStandaloneStorage(string databaseName, string connectionString)
      {
         var layer = TestEnv.SqlLayer;
         return layer.RegisterStandaloneLayers(layer.DeclareDatabase(@this.CurrentTestsDbPoolIfNotCloneContainer(), databaseName, connectionString));
      }

      ///<summary>Installs the combined storage and Tessaging layers for an endpoint that declares its own table set.</summary>
      public IComponentRegistrar CurrentTestsEndpointPersistence(string connectionStringName)
      {
         var layer = TestEnv.SqlLayer;
         return layer.RegisterEndpointLayers(layer.DeclareDatabase(@this.CurrentTestsDbPoolIfNotCloneContainer(), connectionStringName));
      }
   }

   extension(SqlLayer @this)
   {
      ///<summary>Declares the named domain database <paramref name="connectionStringName"/> of this sql layer, the way a consumer declares it.</summary>
      public IComponentRegistrar DeclareDatabase(IComponentRegistrar registrar, string connectionStringName) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlDomainDatabase(connectionStringName),
         SqlLayer.MySql => registrar.MySqlDomainDatabase(connectionStringName),
         SqlLayer.PgSql => registrar.PgSqlDomainDatabase(connectionStringName),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };

      ///<summary>Declares the domain database <paramref name="databaseName"/> of this sql layer with its <paramref name="connectionString"/>, the way a<br/>
      /// consumer that knows its connection string declares it.</summary>
      public IComponentRegistrar DeclareDatabase(IComponentRegistrar registrar, string databaseName, string connectionString) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlDomainDatabase(databaseName, connectionString),
         SqlLayer.MySql => registrar.MySqlDomainDatabase(databaseName, connectionString),
         SqlLayer.PgSql => registrar.PgSqlDomainDatabase(databaseName, connectionString),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };

      private IComponentRegistrar RegisterStandaloneLayers(IComponentRegistrar registrar) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlDocumentDbSqlLayer().MsSqlTeventStoreSqlLayer(),
         SqlLayer.MySql => registrar.MySqlDocumentDbSqlLayer().MySqlTeventStoreSqlLayer(),
         SqlLayer.PgSql => registrar.PgSqlDocumentDbSqlLayer().PgSqlTeventStoreSqlLayer(),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };

      internal IComponentRegistrar RegisterEndpointLayers(IComponentRegistrar registrar)
      {
         @this.RegisterStandaloneLayers(registrar);
         return @this switch
         {
            SqlLayer.MsSql => registrar.MsSqlTessagingSqlLayer(),
            SqlLayer.MySql => registrar.MySqlTessagingSqlLayer(),
            SqlLayer.PgSql => registrar.PgSqlTessagingSqlLayer(),
            _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
         };
      }
   }
}
