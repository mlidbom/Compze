using System.Data.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb;
using Compze.DocumentDb.Exceptions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

public class When_the_interner_cannot_read_its_spelling_table
{
   [PCT] public void a_known_type_is_answered_from_memory_and_an_unknown_type_requires_the_database()
   {
      const string database = "lookup-without-spellings";
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //The specification renames a table of the database, so the database's schema is its own, not one the pool keeps.
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers)
             .CurrentTestsStandaloneStorage(database).RequireIntegrationTestTypeMappings().DocumentDb();
      using IDependencyInjectionContainer container = builder.Build();
      var map = container.Resolve<ITypeMap>();
      var interner = container.Resolve<ITypeIdInterner>();
      var known = map.GetId(typeof(CQRS.UserRegistered));
      var stored = interner.GetOrInternId(known);

      var occupied = Guid.NewGuid();
      container.ExecuteUnitOfWork(scope => scope.Resolve<IDocumentDbUpdater>().Save(occupied, "stored by another type"));

      RenameTheSpellingTable(container.Resolve<global::Compze.DbPool.IDbPool>().DatabaseFor(database));

      var cold = TypeIdInterner.For(container.Resolve<ITypeIdInternerPersistence>(), map);
      cold.LoadedInternedIdsOf(known).Count.Must().Be(0);
      interner.LoadedInternedIdsOf(map.GetId(typeof(Version))).Count.Must().Be(0);
      interner.LoadedInternedIdsOf(known).Single().Must().Be(stored);
      interner.InternedIdsOf(known).Single().Must().Be(stored);
      interner.GetOrInternId(known).Must().Be(stored);
      interner.GetTypeId(stored).Must().Be(known);
      container.ExecuteInIsolatedScope(scope =>
      {
         var documents = scope.Resolve<IDocumentDb>();
         foreach(var key in new[] { Guid.NewGuid(), occupied })
         {
            documents.TryGet<Version>(key, typeof(Version), out _, [], useUpdateLock: false).Must().BeFalse();
            Invoking(() => documents.Remove(key, typeof(Version))).Must().Throw<NoSuchDocumentException>();
            documents.Update([new(key.ToString(), new Version(1, 0))], []);
         }
      });
      Invoking(() => interner.InternedIdsOf(map.GetId(typeof(DateOnly)))).Must().Throw<DbException>()
              .Which.Message.Must().Satisfy(it => it.Contains(TypeIdsTableSchema.Strings.TableName, StringComparison.OrdinalIgnoreCase));
   }

   //Hunt probe (flake-hunt/type-id-interning-rename, MsSql only): what the rename's session waits for, sampled while it runs, and its
   //   own wait totals after; fails with them when the rename takes a second or more.
   static void RenameTheSpellingTable(global::Compze.DbPool.IReservedDatabase database)
   {
      using var connection = database.OpenConnection();
      var sessionId = Convert.ToInt32(Scalar(connection, "SELECT @@SPID"), System.Globalization.CultureInfo.InvariantCulture);
      var samples = new System.Collections.Concurrent.ConcurrentQueue<string>();
      using var done = new ManualResetEventSlim();
      var sampling = System.Diagnostics.Stopwatch.StartNew();
      var sampler = new Thread(() =>
      {
         using var watcher = database.OpenConnection();
         while(!done.Wait(200))
         {
            using var command = watcher.CreateCommand();
            command.CommandText = $"""
                                   SELECT r.status, r.command, r.wait_type, r.wait_time, r.wait_resource, r.last_wait_type, r.blocking_session_id,
                                          wt.wait_type, wt.wait_duration_ms, wt.resource_description
                                   FROM sys.dm_exec_requests r LEFT JOIN sys.dm_os_waiting_tasks wt ON wt.session_id = r.session_id
                                   WHERE r.session_id = {sessionId}
                                   """;
            using var reader = command.ExecuteReader();
            while(reader.Read())
               samples.Enqueue($"{sampling.ElapsedMilliseconds,6} ms: {reader[0]} {reader[1]} wait {reader[2]} {reader[3]} ms '{reader[4]}' last {reader[5]} blocked by {reader[6]} | task {reader[7]} {reader[8]} ms '{reader[9]}'");
         }
      }) { IsBackground = true };
      sampler.Start();
      var renaming = System.Diagnostics.Stopwatch.StartNew();
      Exception? failure = null;
      try
      {
         using var command = connection.CreateCommand();
         command.CommandTimeout = 300;
         command.CommandText = $"EXEC sp_rename '{TypeIdsTableSchema.Strings.TableName}', 'UnavailableSpellings'";
         command.ExecuteNonQuery();
      }
      catch(Exception exception)
      {
         failure = exception;
      }
      renaming.Stop();
      done.Set();
      sampler.Join();
      if(failure == null && renaming.Elapsed < TimeSpan.FromSeconds(1)) return;
      var waits = Rows(connection, "SELECT wait_type, waiting_tasks_count, wait_time_ms, max_wait_time_ms FROM sys.dm_exec_session_wait_stats WHERE session_id = @@SPID ORDER BY wait_time_ms DESC");
      var traces = Rows(connection, "SELECT id, is_default, status, event_count, buffer_count, buffer_size, path FROM sys.traces");
      throw new InvalidOperationException($"""
                                           HUNT: the rename took {renaming.Elapsed.TotalSeconds:0.000} s.
                                           Its session's waits:
                                           {waits}
                                           The server's traces:
                                           {traces}
                                           Samples of its request:
                                           {string.Join(Environment.NewLine, samples)}
                                           """, failure);
   }

   static object? Scalar(DbConnection connection, string sql)
   {
      using var command = connection.CreateCommand();
      command.CommandText = sql;
      return command.ExecuteScalar();
   }

   static string Rows(DbConnection connection, string sql)
   {
      using var command = connection.CreateCommand();
      command.CommandText = sql;
      using var reader = command.ExecuteReader();
      var rows = new List<string>();
      while(reader.Read())
         rows.Add(string.Join(" | ", Enumerable.Range(0, reader.FieldCount).Select(it => reader[it]?.ToString())));
      return string.Join(Environment.NewLine, rows);
   }
}
