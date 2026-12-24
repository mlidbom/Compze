using System.Diagnostics;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.MySql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Teventive.TeventStore.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.MySql.Wiring;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;

namespace Compze.Tests.Common.Matrix;

///<summary>Registers the document db's and the tevent store's layers for the matrix row's sql layer.</summary>
public static class MatrixStoreRegistrations
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Installs the document db and tevent store layers for a container exercising storage outside an endpoint.</summary>
      public IComponentRegistrar RegisterMatrixStandaloneStorage(string connectionStringName)
      {
         var layer = TestEnv.SqlLayer;
         return layer.RegisterStoreSqlLayers(layer.DeclareDatabase(@this.RegisterMatrixDbPoolIfNeeded(), connectionStringName));
      }

      ///<summary>Installs the document db and tevent store layers for a container exercising storage outside an endpoint, on a domain database<br/>
      /// declared with its name and its connection string.</summary>
      public IComponentRegistrar RegisterMatrixStandaloneStorage(string databaseName, string connectionString)
      {
         var layer = TestEnv.SqlLayer;
         return layer.RegisterStoreSqlLayers(layer.DeclareDatabase(@this.RegisterMatrixDbPoolIfNeeded(), databaseName, connectionString));
      }

      ///<summary>Registers the document db's and the tevent store's layers on the domain database this registrar has declared.</summary>
      public IComponentRegistrar RegisterMatrixStoreSqlLayers() => TestEnv.SqlLayer.RegisterStoreSqlLayers(@this);
   }

   extension(SqlLayer @this)
   {
      internal IComponentRegistrar RegisterStoreSqlLayers(IComponentRegistrar registrar) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlDocumentDbSqlLayer().MsSqlTeventStoreSqlLayer(),
         SqlLayer.MySql => registrar.MySqlDocumentDbSqlLayer().MySqlTeventStoreSqlLayer(),
         SqlLayer.PgSql => registrar.PgSqlDocumentDbSqlLayer().PgSqlTeventStoreSqlLayer(),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };
   }
}
