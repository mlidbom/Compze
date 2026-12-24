using System.Diagnostics;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Wiring;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Declares a domain database of a <see cref="SqlLayer"/>.</summary>
public static class MatrixDomainDatabaseRegistrations
{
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
   }
}
