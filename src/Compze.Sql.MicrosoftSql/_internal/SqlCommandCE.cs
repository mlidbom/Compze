using System.Data;
using Compze.Contracts;
using static Compze.Contracts.Contract;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace Compze.Sql.MicrosoftSql._internal;

///<summary>Executes SQL text batches that can start with an extra result set, so a cancellation during SqlClient startup
/// reaches the running batch. Schema batches that require their first statement to come first use SqlClient directly.</summary>
static class SqlCommandCE
{
   extension(SqlCommand @this)
   {
      public Task<object?> ExecuteCancellableScalarAsync(CancellationToken cancellationToken) =>
         cancellationToken.CanBeCanceled
            ? @this.UseCancellableReaderAsync(ReadScalarAsync, cancellationToken)
            : @this.ExecuteScalarAsync(cancellationToken);

      public Task<int> ExecuteCancellableNonQueryAsync(CancellationToken cancellationToken) =>
         cancellationToken.CanBeCanceled
            ? @this.UseCancellableReaderAsync(ReadAffectedRowCountAsync, cancellationToken)
            : @this.ExecuteNonQueryAsync(cancellationToken);

      ///<summary>Passes the reader at the original batch's first result to <paramref name="read"/>. Cancellation stays
      /// registered until the reader closes, including while it consumes subsequent results and output parameters.</summary>
      public async Task<TResult> UseCancellableReaderAsync<TResult>(Func<SqlDataReader, Task<TResult>> read, CancellationToken cancellationToken)
      {
         if(!cancellationToken.CanBeCanceled)
         {
            var nativeReader = await @this.ExecuteReaderAsync(cancellationToken).caf();
            await using var _ = nativeReader.caf();
            return await read(nativeReader).caf();
         }

         cancellationToken.ThrowIfCancellationRequested();
         var batch = @this.CommandText;
         State.Assert(@this.CommandType == CommandType.Text && batch.Length > 0);
         try
         {
            //hack: Flush a first result before the original batch can block. SqlClient may lose its startup cancellation.
            //   Registering Cancel after that result also interrupts a batch whose token was already cancelled.
            //   See dev_docs/hacks-and-fragile-ways.md.
            @this.CommandText = "SELECT 0; RAISERROR(N'', 0, 1) WITH NOWAIT;\n" + batch;
            var reader = await @this.ExecuteReaderAsync(CancellationToken.None).caf();
            using var interruptRunningBatch = cancellationToken.Register(@this.Cancel);
            await using var _ = reader.caf();
            await reader.NextResultAsync(CancellationToken.None).caf();
            return await read(reader).caf();
         }
         finally
         {
            @this.CommandText = batch;
         }
      }
   }

   static async Task<object?> ReadScalarAsync(SqlDataReader reader) =>
      await reader.ReadAsync(CancellationToken.None).caf() ? reader.GetValue(0) : null;

   static async Task<int> ReadAffectedRowCountAsync(SqlDataReader reader)
   {
      while(await reader.NextResultAsync(CancellationToken.None).caf()) { }
      return reader.RecordsAffected;
   }
}
