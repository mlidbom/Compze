using BenchmarkDotNet.Attributes;
using Compze.Sql.MicrosoftSql.Wiring;
using Microsoft.Data.SqlClient;

namespace Compze.Tests.Benchmarks.Sql;

///<summary>One cancellable command on an open SQL Server connection. A session-local temporary table lets the insert
/// commit one row each time, independently of other runs.</summary>
[MemoryDiagnoser]
public class SqlServerCommandBenchmarks : IDisposable
{
   readonly CancellationTokenSource _cancellation = new();
   SqlConnection _connection = null!;
   Func<SqlCommand, CancellationToken, Task<object?>> _scalar = null!;
   Func<SqlCommand, CancellationToken, Task<int>> _nonQuery = null!;
   Func<SqlCommand, Func<SqlDataReader, Task<int>>, CancellationToken, Task<int>> _useReader = null!;

   [GlobalSetup] public void OpenConnection()
   {
      // Bind the internal methods once, outside the measurements, as in SnapshotSerializerAloneBenchmarks.
      var methods = typeof(MsSqlDomainDatabaseRegistrar).Assembly.GetType("Compze.Sql.MicrosoftSql._internal.SqlCommandCE", throwOnError: true)!;
      _scalar = methods.GetMethod("ExecuteCancellableScalarAsync")!.CreateDelegate<Func<SqlCommand, CancellationToken, Task<object?>>>();
      _nonQuery = methods.GetMethod("ExecuteCancellableNonQueryAsync")!.CreateDelegate<Func<SqlCommand, CancellationToken, Task<int>>>();
      _useReader = methods.GetMethod("UseCancellableReaderAsync")!.MakeGenericMethod(typeof(int))
                          .CreateDelegate<Func<SqlCommand, Func<SqlDataReader, Task<int>>, CancellationToken, Task<int>>>();
      _connection = new SqlConnection(Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                     ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True");
      _connection.Open();
      using var create = _connection.CreateCommand();
      create.CommandText = "CREATE TABLE #Inserted (Value int NOT NULL)";
      create.ExecuteNonQuery();
   }

   [GlobalCleanup] public void Dispose()
   {
      _connection.Dispose();
      _cancellation.Dispose();
      GC.SuppressFinalize(this);
   }

   [Benchmark] public async Task<object?> Scalar()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = "SELECT 42";
      return await _scalar(command, _cancellation.Token);
   }

   [Benchmark] public async Task<int> InsertOneRow()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = "INSERT #Inserted VALUES (42)";
      return await _nonQuery(command, _cancellation.Token);
   }

   [Benchmark] public async Task<int> ReadThreeRows()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = "SELECT Value FROM (VALUES (1), (2), (3)) rows_(Value)";
      return await _useReader(command, Sum, _cancellation.Token);
   }

   async Task<int> Sum(SqlDataReader reader)
   {
      var sum = 0;
      while(await reader.ReadAsync(_cancellation.Token)) sum += reader.GetInt32(0);
      return sum;
   }
}
