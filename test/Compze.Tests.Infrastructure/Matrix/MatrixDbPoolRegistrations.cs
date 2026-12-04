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
   extension(IComponentRegistrar @this)
   {
      ///<summary>Installs the active row's serializers and database pool the first time a root needs pooled storage. Clones reuse that selection.</summary>
      public IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TimeSpan? reservationLength = null)
      {
         if(@this.IsRegistered<global::Compze.DbPool.DbPool>()) return @this;
         Contract.State.Assert(!@this.IsClone, () => "Select the pool on the root before cloning.");
         @this.CurrentTestsSerializersIfNotClonedContainer();
         return TestEnv.SqlLayer.RegisterDbPool(@this, reservationLength);
      }
   }

   extension(SqlLayer @this)
   {
      /// <summary>Registers only the selected database pool, so deployments that share a test database
      /// can each compose a serializer with their own type mappings.</summary>
      public IComponentRegistrar RegisterDbPool(IComponentRegistrar registrar, TimeSpan? reservationLength = null) => @this switch
      {
         SqlLayer.MsSql => reservationLength is {} length ? registrar.MsSqlTestDatabases(length) : registrar.MsSqlTestDatabases(),
         SqlLayer.MySql => reservationLength is {} length ? registrar.MySqlTestDatabases(length) : registrar.MySqlTestDatabases(),
         SqlLayer.PgSql => reservationLength is {} length ? registrar.PgSqlTestDatabases(length) : registrar.PgSqlTestDatabases(),
         SqlLayer.Sqlite => reservationLength is {} length ? registrar.SqliteTestDatabases(length) : registrar.SqliteTestDatabases(),
         SqlLayer.SqliteMemory => reservationLength is {} length ? registrar.SqliteMemoryTestDatabases(length) : registrar.SqliteMemoryTestDatabases(),
         _ => throw new ArgumentOutOfRangeException(nameof(@this))
      };
   }
}
