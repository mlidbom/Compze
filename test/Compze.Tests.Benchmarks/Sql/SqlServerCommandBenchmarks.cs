using BenchmarkDotNet.Attributes;
using Microsoft.Data.SqlClient;

namespace Compze.Tests.Benchmarks.Sql;

///<summary>One cancellable command on an open SQL Server connection. A session-local temporary table lets the insert
/// commit one row each time, independently of other runs.</summary>
[MemoryDiagnoser]
public class SqlServerCommandBenchmarks
{
   readonly CancellationTokenSource _cancellation = new();
   SqlConnection _connection = null!;

   [GlobalSetup] public void OpenConnection()
   {
      _connection = new SqlConnection(Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                     ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True");
      _connection.Open();
      using var create = _connection.CreateCommand();
      create.CommandText = "CREATE TABLE #Inserted (Value int NOT NULL)";
      create.ExecuteNonQuery();
   }

   [GlobalCleanup] public void CloseConnection()
   {
      _connection.Dispose();
      _cancellation.Dispose();
   }

   [Benchmark] public async Task<object?> Scalar()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = "SELECT 42";
      return await command.ExecuteScalarAsync(_cancellation.Token);
   }

   [Benchmark] public async Task<int> InsertOneRow()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = "INSERT #Inserted VALUES (42)";
      return await command.ExecuteNonQueryAsync(_cancellation.Token);
   }

   [Benchmark] public async Task<int> ReadThreeRows()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = "SELECT Value FROM (VALUES (1), (2), (3)) rows_(Value)";
      await using var reader = await command.ExecuteReaderAsync(_cancellation.Token);
      var sum = 0;
      while(await reader.ReadAsync(_cancellation.Token)) sum += reader.GetInt32(0);
      return sum;
   }
}
