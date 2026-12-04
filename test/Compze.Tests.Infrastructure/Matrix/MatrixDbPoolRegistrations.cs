using Compze.Contracts;
using Compze.DbPool;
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
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does: the<br/>
      /// specifications of production's schema creation do the latter.</param>
      public IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool)
      {
         if(@this.IsRegistered<global::Compze.DbPool.DbPool>()) return @this;
         Contract.State.Assert(!@this.IsClone, () => "Select the pool on the root before cloning.");
         @this.CurrentTestsSerializersIfNotClonedContainer();
         return TestEnv.SqlLayer.RegisterDbPool(@this, schemas);
      }
   }

   extension(SqlLayer @this)
   {
      /// <summary>Registers only the selected database pool, so deployments that share a test database
      /// can each compose a serializer with their own type mappings.</summary>
      ///<param name="registrar">The root's registrar.</param>
      ///<param name="schemas">Whether a server's pool sets the databases' schemas up, or leaves them to their users. SQLite's leave them.</param>
      public IComponentRegistrar RegisterDbPool(IComponentRegistrar registrar, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlTestDatabases(schemas),
         SqlLayer.MySql => registrar.MySqlTestDatabases(schemas),
         SqlLayer.PgSql => registrar.PgSqlTestDatabases(schemas),
         SqlLayer.Sqlite => registrar.SqliteTestDatabases(),
         SqlLayer.SqliteMemory => registrar.SqliteMemoryTestDatabases(),
         _ => throw new ArgumentOutOfRangeException(nameof(@this))
      };
   }
}
