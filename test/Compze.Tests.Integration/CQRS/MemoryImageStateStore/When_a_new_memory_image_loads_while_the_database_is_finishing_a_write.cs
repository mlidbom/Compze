using System.Data.Common;
using System.Globalization;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using System.Diagnostics;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class When_a_new_memory_image_loads_while_the_database_is_finishing_a_write : Given_a_memory_image_state_store_kept_in_the_domain_database
{
   [PCT] public async Task its_first_read_waits_and_sees_the_committed_deletion()
   {
      InUnitOfWorkOf(TheMemoryImage, updater => StoredVocab.Create(updater, VocabId, "original"));
      var successor = TheNextMemoryImage();
      await using var writer = await ReservedDatabase.OpenASessionOfItsOwnAsync();
      await using var deleting = await writer.BeginTransactionAsync();
      await using var command = writer.CreateCommand();
      command.Transaction = deleting;
      command.CommandText = "DELETE FROM MemoryImageStateStoreTaggregate";
      (await command.ExecuteNonQueryAsync()).Must().Be(1);

      var reading = TaskCE.RunOnDedicatedThreadAsync(() => ReaderOf(successor).TryGet<StoredVocab>(VocabId, out _));
      try
      {
         await WaitForTheDatabaseToBlockTheReader(command, reading);
      }
      finally
      {
         await deleting.CommitAsync();
      }
      (await reading).Must().BeFalse();
   }

   ///<summary>Releases the writer only once the database confirms a reader is waiting for it. If the read already finished,
   /// the assertion observes which version it returned.</summary>
   static async Task WaitForTheDatabaseToBlockTheReader(DbCommand writersCommand, Task reading)
   {
      writersCommand.CommandText = TestEnv.SqlLayer switch
      {
         SqlLayer.PgSql => "SELECT COUNT(*) FROM pg_stat_activity WHERE pg_backend_pid() = ANY(pg_blocking_pids(pid))",
         SqlLayer.MsSql => "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id = @@SPID",
         SqlLayer.MySql => """
                           SELECT COUNT(*) FROM performance_schema.data_lock_waits w
                           JOIN performance_schema.threads t ON t.THREAD_ID = w.BLOCKING_THREAD_ID
                           WHERE t.PROCESSLIST_ID = CONNECTION_ID()
                           """,
         _ => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
      using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
      while(!reading.IsCompleted && Convert.ToInt64(await writersCommand.ExecuteScalarAsync(deadline.Token), CultureInfo.InvariantCulture) == 0)
         await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token);
   }
}
