using System.Diagnostics;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.MicrosoftSql.Wiring;
using Compze.Tessaging.MySql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>Registers what an exactly-once endpoint needs of the matrix row's sql layer.</summary>
public static class MatrixEndpointPersistenceRegistrations
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Declares the domain database <paramref name="connectionStringName"/>, on the matrix row's database pool unless the root has one, and<br/>
      /// registers Tessaging's sql layer on it.</summary>
      public IComponentRegistrar RegisterMatrixEndpointPersistence(string connectionStringName)
      {
         var layer = TestEnv.SqlLayer;
         return layer.RegisterTessagingSqlLayer(layer.DeclareDatabase(@this.RegisterMatrixDbPoolIfNeeded(), connectionStringName));
      }
   }

   extension(SqlLayer @this)
   {
      internal IComponentRegistrar RegisterTessagingSqlLayer(IComponentRegistrar registrar) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlTessagingSqlLayer(),
         SqlLayer.MySql => registrar.MySqlTessagingSqlLayer(),
         SqlLayer.PgSql => registrar.PgSqlTessagingSqlLayer(),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };
   }
}
