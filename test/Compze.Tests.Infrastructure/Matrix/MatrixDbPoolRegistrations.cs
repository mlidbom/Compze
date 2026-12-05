using Compze.Contracts;
using Compze.DbPool;
using Compze.Sql.MicrosoftSql.Testing;
using Compze.Sql.MySql.Testing;
using Compze.Sql.PostgreSql.Testing;
using Compze.Sql.Sqlite.Testing;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Sql.Testing;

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
      public IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         @this.CurrentTestsDbPoolIfNotCloneContainer(reservationLength: null, schemas);

      ///<summary><see cref="CurrentTestsDbPoolIfNotCloneContainer(IComponentRegistrar, TestDatabaseSchemas)"/>, with reservations that each last<br/>
      /// <paramref name="reservationLength"/> rather than the pool's default.</summary>
      public IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         @this.CurrentTestsDbPoolIfNotCloneContainer((TimeSpan?)reservationLength, schemas);

      IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TimeSpan? reservationLength, TestDatabaseSchemas schemas)
      {
         if(@this.IsRegistered<global::Compze.DbPool.IDbPool>()) return @this;
         Contract.State.Assert(!@this.IsClone, () => "Select the pool on the root before cloning.");
         @this.CurrentTestsSerializersIfNotClonedContainer();
         return TestEnv.SqlLayer.RegisterDbPool(@this, schemas, reservationLength);
      }
   }

   extension(SqlLayer @this)
   {
      /// <summary>Registers only the selected database pool, so deployments that share a test database
      /// can each compose a serializer with their own type mappings.</summary>
      ///<param name="registrar">The root's registrar.</param>
      ///<param name="schemas">Whether a server's pool sets the databases' schemas up, or leaves them to their users. SQLite's leave them.</param>
      ///<param name="reservationLength">How long each reservation lasts: the pool's default when null.</param>
      public IComponentRegistrar RegisterDbPool(IComponentRegistrar registrar, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool, TimeSpan? reservationLength = null) => @this switch
      {
         SqlLayer.MsSql => reservationLength is {} length ? registrar.MsSqlTestDatabases(length, schemas) : registrar.MsSqlTestDatabases(schemas),
         SqlLayer.MySql => reservationLength is {} length ? registrar.MySqlTestDatabases(length, schemas) : registrar.MySqlTestDatabases(schemas),
         SqlLayer.PgSql => reservationLength is {} length ? registrar.PgSqlTestDatabases(length, schemas) : registrar.PgSqlTestDatabases(schemas),
         SqlLayer.Sqlite => reservationLength is {} length ? registrar.SqliteTestDatabases(length) : registrar.SqliteTestDatabases(),
         SqlLayer.SqliteMemory => reservationLength is {} length ? registrar.SqliteMemoryTestDatabases(length) : registrar.SqliteMemoryTestDatabases(),
         _ => throw new ArgumentOutOfRangeException(nameof(@this))
      };
   }
}
