using Compze.Contracts;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DbPool.Sqlite;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Selects the current row's database pool for a standalone container or a shared root.</summary>
public static class MatrixDbPoolRegistrations
{
   //review-naming: MatrixDbPoolRegistrations in the suite's matrix composition.
   public static IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(this IComponentRegistrar registrar)
   {
      if(registrar.IsRegistered<global::Compze.DbPool.DbPool>()) return registrar;
      Contract.State.Assert(!registrar.IsClone, () => "Select the pool on the root before cloning.");
      registrar.CurrentTestsSerializersIfNotClonedContainer();
      return TestEnv.SqlLayer.RegisterDbPool(registrar);
   }

   internal static IComponentRegistrar RegisterDbPool(this SqlLayer layer, IComponentRegistrar registrar) => layer switch
   {
      SqlLayer.MsSql => registrar.MsSqlTestDatabases(),
      SqlLayer.MySql => registrar.MySqlTestDatabases(),
      SqlLayer.PgSql => registrar.PgSqlTestDatabases(),
      SqlLayer.Sqlite => registrar.SqliteTestDatabases(),
      SqlLayer.SqliteMemory => registrar.SqliteMemoryTestDatabases(),
      _ => throw new ArgumentOutOfRangeException(nameof(layer))
   };
}
