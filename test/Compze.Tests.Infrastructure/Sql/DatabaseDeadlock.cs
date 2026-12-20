using System.Data.Common;
using Compze.DbPool;

namespace Compze.Tests.Infrastructure.Sql;

static class DatabaseDeadlock
{
   internal static async Task<DbException> GetVictimExceptionAsync(IReservedDatabase database)
   {
      await using var first = database.OpenIndependentSession();
      await using var second = database.OpenIndependentSession();
      await using var setup = first.CreateCommand();
      setup.CommandText = "CREATE TABLE DeadlockRows (Id INT NOT NULL PRIMARY KEY, Amount INT NOT NULL)";
      await setup.ExecuteNonQueryAsync();
      try
      {
         setup.CommandText = "INSERT INTO DeadlockRows (Id, Amount) VALUES (1, 0), (2, 0)";
         await setup.ExecuteNonQueryAsync();
         return await DeadlockAsync(first, second);
      }
      finally
      {
         setup.CommandText = "DROP TABLE DeadlockRows";
         await setup.ExecuteNonQueryAsync();
      }
   }

   static async Task<DbException> DeadlockAsync(DbConnection first, DbConnection second)
   {
      await using var one = await first.BeginTransactionAsync();
      await using var two = await second.BeginTransactionAsync();
      await UpdateAsync(one, 1);
      await UpdateAsync(two, 2);

      return await RunConflictingUpdatesAsync(one, two);
   }

   static async Task<DbException> RunConflictingUpdatesAsync(DbTransaction one, DbTransaction two)
   {
      var outcomes = await Task.WhenAll(TryUpdateAsync(one, 2), TryUpdateAsync(two, 1));
      return outcomes.OfType<DbException>().Single();

      static async Task<DbException?> TryUpdateAsync(DbTransaction transaction, int row)
      {
         try
         {
            await UpdateAsync(transaction, row);
            return null;
         }
         catch(DbException victim)
         {
            return victim;
         }
      }
   }

   static async Task UpdateAsync(DbTransaction transaction, int row)
   {
      await using var command = transaction.Connection!.CreateCommand();
      command.Transaction = transaction;
      command.CommandText = row == 1
                               ? "UPDATE DeadlockRows SET Amount = Amount + 1 WHERE Id = 1"
                               : "UPDATE DeadlockRows SET Amount = Amount + 1 WHERE Id = 2";
      await command.ExecuteNonQueryAsync();
   }
}
