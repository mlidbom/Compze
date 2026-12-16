using Compze.Contracts;
using Compze.DbPool;
using Compze.Sql.MicrosoftSql.Testing;
using Compze.Sql.MySql.Testing;
using Compze.Sql.PostgreSql.Testing;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Sql.Testing;
using System.Diagnostics;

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
      ///<param name="durability">Whether a commit to the databases returns before or after the server has it on disk:<br/>
      /// <see cref="CommitDurability.Fastest"/>, the fastest the DbPool service can give, unless given. A performance test asks for <see cref="PerformanceTestDatabases.CommitDurability"/>.</param>
      public IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool, CommitDurability durability = CommitDurability.Fastest) =>
         @this.CurrentTestsDbPoolIfNotCloneContainer(reservationLength: null, schemas, durability);

      ///<summary><see cref="CurrentTestsDbPoolIfNotCloneContainer(IComponentRegistrar, TestDatabaseSchemas, CommitDurability)"/>, with reservations<br/>
      /// that each last <paramref name="reservationLength"/> rather than the pool's default.</summary>
      public IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool,
                                                                       CommitDurability durability = CommitDurability.Fastest) =>
         @this.CurrentTestsDbPoolIfNotCloneContainer((TimeSpan?)reservationLength, schemas, durability);

      ///<summary>Registers the current test's database pool on this root, whose databases each have one pooled connection, and whose endpoints<br/>
      /// create their tables, as production does: a second writer can complete only after the first released it. Hosts that reuse the root,<br/>
      /// <see cref="CurrentTestsEndpointHost.Create(Compze.DependencyInjection.Abstractions.IDependencyInjectionContainer)"/>, get the same<br/>
      /// databases each time.</summary>
      public IComponentRegistrar CurrentTestsDbPoolWithOneConnectionPerDatabase() =>
         @this.CurrentTestsDbPoolWithConnectionLimitPerDatabase(1);

      ///<summary>Limits each database's connection pool so the specification can run more tries than there are connections.<br/>
      /// The endpoints create their own tables.</summary>
      public IComponentRegistrar CurrentTestsDbPoolWithConnectionLimitPerDatabase(int maximumConnections)
      {
         Contract.State.Assert(!@this.IsClone && !@this.IsRegistered<IDbPool>(), () => "Select the pool on the root, once.");
         @this.CurrentTestsSerializersIfNotClonedContainer();
         return TestEnv.SqlLayer.RegisterDbPoolWithConnectionLimit(@this, TestDatabaseSchemas.CreatedByTheirUsers, maximumConnections);
      }

      IComponentRegistrar CurrentTestsDbPoolIfNotCloneContainer(TimeSpan? reservationLength, TestDatabaseSchemas schemas, CommitDurability durability)
      {
         if(@this.IsRegistered<IDbPool>()) return @this;
         Contract.State.Assert(!@this.IsClone, () => "Select the pool on the root before cloning.");
         @this.CurrentTestsSerializersIfNotClonedContainer();
         return TestEnv.SqlLayer.RegisterDbPool(@this, schemas, reservationLength, durability);
      }
   }

   extension(SqlLayer @this)
   {
      /// <summary>Registers only the selected database pool, so deployments that share a test database
      /// can each compose a serializer with their own type mappings.</summary>
      ///<param name="registrar">The root's registrar.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users.</param>
      ///<param name="reservationLength">How long each reservation lasts: the pool's default when null.</param>
      ///<param name="durability">Whether a commit to the databases returns before or after the server has it on disk.</param>
      public IComponentRegistrar RegisterDbPool(IComponentRegistrar registrar, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool, TimeSpan? reservationLength = null,
                                                CommitDurability durability = CommitDurability.Fastest) => @this switch
      {
         SqlLayer.MsSql => reservationLength is {} length ? registrar.MsSqlTestDatabases(length, schemas, durability: durability) : registrar.MsSqlTestDatabases(schemas, durability: durability),
         SqlLayer.MySql => reservationLength is {} length ? registrar.MySqlTestDatabases(length, schemas, durability: durability) : registrar.MySqlTestDatabases(schemas, durability: durability),
         SqlLayer.PgSql => reservationLength is {} length ? registrar.PgSqlTestDatabases(length, schemas, durability: durability) : registrar.PgSqlTestDatabases(schemas, durability: durability),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };

      IComponentRegistrar RegisterDbPoolWithConnectionLimit(IComponentRegistrar registrar, TestDatabaseSchemas schemas, int maximumConnections) => @this switch
      {
         SqlLayer.MsSql => registrar.MsSqlTestDatabases(schemas, connectionSettings: it =>
         {
            it.MinPoolSize = 0;
            it.MaxPoolSize = maximumConnections;
         }),
         SqlLayer.MySql => registrar.MySqlTestDatabases(schemas, connectionSettings: it =>
         {
            it.MinimumPoolSize = 0;
            it.MaximumPoolSize = checked((uint)maximumConnections);
         }),
         SqlLayer.PgSql => registrar.PgSqlTestDatabases(schemas, connectionSettings: it =>
         {
            it.MinPoolSize = 0;
            it.MaxPoolSize = maximumConnections;
         }),
         _ => throw new UnreachableException($"{@this} is not a {nameof(SqlLayer)}.")
      };
   }
}
