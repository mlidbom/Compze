using Compze.DbPool.Sqlite;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.xUnitBDD;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Compze.DbPool.Tests.Reservations;

public class When_a_pool_cannot_read_the_reservations
{
   const string IsolatedDirectoryVariable = "COMPZE_UNREADABLE_RESERVATIONS_SPECIFICATION_DIRECTORY";

   [XF] public async Task it_preserves_the_reservations_and_the_database_already_in_use()
   {
      Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux lets this child isolate its real DbPool state with XDG_DATA_HOME.");
      var directory = Directory.CreateTempSubdirectory("compze-unreadable-reservations-");
      try
      {
         var output = await ExplicitTestInAChildProcess.RunAsync(typeof(When_a_pool_cannot_read_the_reservations), nameof(reserve_with_a_real_pool_in_private_local_application_data),
                                                                  TimeSpan.FromSeconds(45), new Dictionary<string, string>
                                                                  {
                                                                     ["XDG_DATA_HOME"] = directory.FullName,
                                                                     [IsolatedDirectoryVariable] = directory.FullName,
                                                                     ["COMPOSABLE_SQLITE_DATABASE_POOL_BASE_DIRECTORY"] = directory.CreateSubdirectory("databases").FullName
                                                                  });
         output.Must().Contain(ExplicitTestInAChildProcess.SummaryOfOnePassingTest);
      }
      finally { directory.Delete(recursive: true); }
   }

   [XF(Explicit = true)] public async Task reserve_with_a_real_pool_in_private_local_application_data()
   {
      var isolatedDirectory = Environment.GetEnvironmentVariable(IsolatedDirectoryVariable) ?? throw new InvalidOperationException("Run this specification through its parent so its reservations are isolated.");
      Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).Must().Be(isolatedDirectory);
      await using var container = SqlitePool();
      await using var releasing = SqlitePool();
      var pool = container.Resolve<DbPool>();
      var heldDatabase = await pool.ConnectionStringForAsync("already held");
      await using var connection = new SqliteConnection(heldDatabase);
      await connection.OpenAsync(TestContext.Current.CancellationToken);
      await using var command = connection.CreateCommand();
      command.CommandText = "CREATE TABLE held_value AS SELECT 42 AS value";
      await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
      await connection.CloseAsync();
      var poolReleasingItsReservation = releasing.Resolve<DbPool>();
      await poolReleasingItsReservation.ConnectionStringForAsync("to be released");

      var file = Directory.GetFiles(isolatedDirectory, "*.mmf", SearchOption.AllDirectories).Single();
      var reservations = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
      byte[] unreadableReservation = [1, 0, 0, 0, 0xff]; // Not an interprocess object's file in this version's format, so no pool can read it.
      try
      {
         await File.WriteAllBytesAsync(file, unreadableReservation, TestContext.Current.CancellationToken);
         MustActions.Invoking(() => pool.ConnectionStringFor("new reservation")).Must().Throw<InterprocessObjectDeserializationException>();
         MustActions.Invoking(poolReleasingItsReservation.Dispose).Must().Throw<InterprocessObjectDeserializationException>();
         (await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken)).Must().SequenceEqual(unreadableReservation);
      }
      finally { await File.WriteAllBytesAsync(file, reservations, CancellationToken.None); }

      (await pool.ConnectionStringForAsync("new reservation")).Must().NotBe(heldDatabase);
      await connection.OpenAsync(TestContext.Current.CancellationToken);
      command.CommandText = "SELECT value FROM held_value";
      (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).Must().Be(42L);
   }

   static IDependencyInjectionContainer SqlitePool() => DIContainer.Microsoft.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.DbPool(TimeSpan.FromMinutes(2)).SqliteDbPoolSqlLayer()).Build();
}
