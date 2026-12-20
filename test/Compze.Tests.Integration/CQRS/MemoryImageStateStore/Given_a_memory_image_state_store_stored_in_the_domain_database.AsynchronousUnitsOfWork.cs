using Compze.DependencyInjection;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_stored_in_the_domain_database
{
   ///<summary>An asynchronous unit of work, called on a thread of its own, adds a vocab, and the database server holds the store's write of<br/>
   /// the vocab's row, on a lock the specification holds, until the specification releases it.</summary>
   public class when_the_database_server_holds_the_write_of_an_asynchronous_unit_of_work_that_adds_a_vocab : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(15);

      ///<summary>How long the call may take to return while the write is held: it awaits the write, so it returns as soon as the write waits.</summary>
      static readonly TimeSpan CallReturnTimeout = TimeSpan.FromSeconds(5);

      bool _hasCallReturnedDuringBlockedWrite;
      bool _isUnitOfWorkWaitingForWrite;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var memoryImage = MemoryImage;
         _ = GetReader(memoryImage).TryGet<StoredVocab>(VocabId, out _); //Loads the memory image, before the write is held.
         Task? unitOfWork = null;
         Task calling;
         await using(var writeBlocker = await ServerDatabaseCommandBlocker.HoldAsync(ReservedDatabase, IsTaggregateRowWrite))
         {
            calling = Task.Factory.StartNew(() => unitOfWork = memoryImage.ScopeFactory.ExecuteUnitOfWorkAsync(scope =>
                                                                  {
                                                                     StoredVocab.Create(scope.Resolve<ITaggregateStoreUpdater>(), VocabId, "taberu");
                                                                     return Task.CompletedTask;
                                                                  }),
                                            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            await writeBlocker.AwaitBlockedAsync(WriteTimeout);
            _hasCallReturnedDuringBlockedWrite = await IsCompletedWithinTimeoutAsync(calling, CallReturnTimeout);
            _isUnitOfWorkWaitingForWrite = unitOfWork is { IsCompleted: false };
         }

         await calling.WaitAsync(WriteTimeout);
         await unitOfWork!.WaitAsync(WriteTimeout);
      }

      [PCT] public void the_call_returned_while_the_write_was_held() => _hasCallReturnedDuringBlockedWrite.Must().BeTrue();

      [PCT] public void the_unit_of_work_it_returned_waited_for_the_write() => _isUnitOfWorkWaitingForWrite.Must().BeTrue();

      [PCT] public async Task once_the_write_is_released_the_next_memory_image_has_the_vocab() =>
         GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Question.Must().Be("taberu");

      ///<summary>Whether <paramref name="sql"/> writes a row of the store's tables: in PostgreSQL by a call of the function that writes one, in<br/>
      /// MySQL and SQL Server by an insert or an update.</summary>
      static bool IsTaggregateRowWrite(string sql) =>
         sql.Contains("SELECT WriteMemoryImageRow(", StringComparison.Ordinal)
      || sql.Contains("INSERT INTO MemoryImageStateStoreTaggregate", StringComparison.Ordinal)
      || sql.Contains("UPDATE MemoryImageStateStoreTaggregate", StringComparison.Ordinal);

      static async Task<bool> IsCompletedWithinTimeoutAsync(Task call, TimeSpan time)
      {
         try
         {
            await call.WaitAsync(time);
            return true;
         }
         catch(TimeoutException)
         {
            return false;
         }
      }
   }
}
