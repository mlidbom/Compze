using System.Data;
using Compze.Contracts;
using static Compze.Contracts.Contract;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace Compze.TypeIdentifiers.Sql.MicrosoftSql._internal;

static class SqlCommandBX
{
   extension(SqlCommand @this)
   {
      ///<summary>Reads the first column of the first row of a SQL text batch. A cancellation during SqlClient startup
      /// is applied once SQL Server sends a first result, before the original batch can wait on a row lock.</summary>
      public async Task<object?> ExecuteCancellableScalarAsync(CancellationToken cancellationToken)
      {
         if(!cancellationToken.CanBeCanceled) return await @this.ExecuteScalarAsync(cancellationToken).caf();

         cancellationToken.ThrowIfCancellationRequested();
         var batch = @this.CommandText;
         State.Assert(@this.CommandType == CommandType.Text && batch.Length > 0);
         try
         {
            //hack: Flush a first result before the original batch can block. SqlClient may lose its startup cancellation.
            //   Registering Cancel after that result also interrupts a batch whose token was already cancelled.
            //   See dev_docs/hacks-and-fragile-ways.md.
#pragma warning disable CA2100 //review: Puts a constant before the SQL the command already has, which Compze's sql layers wrote.
            @this.CommandText = "SELECT 0; RAISERROR(N'', 0, 1) WITH NOWAIT;\n" + batch;
#pragma warning restore CA2100
            var reader = await @this.ExecuteReaderAsync(CancellationToken.None).caf();
            await using var _ = reader.caf();
            using var interruptRunningBatch = cancellationToken.Register(@this.Cancel);
            if(!await reader.NextResultAsync(CancellationToken.None).caf()) return null;
            return await reader.ReadAsync(CancellationToken.None).caf() ? reader.GetValue(0) : null;
         }
         finally
         {
#pragma warning disable CA2100 //review: Restores the SQL the command had, which Compze's sql layers wrote.
            @this.CommandText = batch;
#pragma warning restore CA2100
         }
      }
   }
}
