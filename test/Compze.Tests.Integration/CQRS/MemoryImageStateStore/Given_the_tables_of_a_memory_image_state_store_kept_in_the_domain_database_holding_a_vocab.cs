using Compze.Threading.Tasks;
using System.Data.Common;
using System.Globalization;
using System.Transactions;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The tables of a memory image state store kept in a domain database of the current test's persistence layer, holding a vocab that a<br/>
/// memory image added before it was disposed, so that nothing holds them. Batches hold the tables through <see cref="ITaggregateTables"/>, from<br/>
/// a container that never uses the store, and each memory image is a container of its own, as each process is: each declared to wait for the<br/>
/// tables as long as each nested class says.</summary>
public abstract class Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab : UniversalTestBase
{
   const string DomainDatabase = "tables-held-for-a-batch";
   const string TheTablesLock = "Compze.Teventive.MemoryImageStateStore";

   ///<summary>What the batches of each nested class hold the tables for.</summary>
   protected const string Purpose = "the conversion of the vocabs to their second version";

   ///<summary>The container each memory image, and the batches' container, is a clone of: clones share its database of the test database pool.</summary>
   readonly IDependencyInjectionContainer _composition;

   readonly IDependencyInjectionContainer _theBatches;
   readonly List<IDependencyInjectionContainer> _memoryImages = [];

   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   ///<summary>The tables, as the batches' container holds them.</summary>
   protected ITaggregateTables Tables { get; }

   protected Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab(WaitTimeout memoryImagesWaitForTheTables)
   {
      _composition = BuildTheComposition(memoryImagesWaitForTheTables);
      _theBatches = _composition.CloneAndBuild();
      Tables = _theBatches.RootResolver.Resolve<ITaggregateTables>();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      var theFirst = ANewMemoryImage();
      InUnitOfWorkOf(theFirst, taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
      await DisposeTheMemoryImageAsync(theFirst);
   }

   static IDependencyInjectionContainer BuildTheComposition(WaitTimeout memoryImagesWaitForTheTables)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDomainDatabaseWithTheMemoryImageStateStoresSqlLayer(DomainDatabase);
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                                                                          .WaitingForAnotherMemoryImageToReleaseTheStorage(memoryImagesWaitForTheTables)
                                                                                                          .StoredInTheDomainDatabase(rows => rows.ClassNamed<StoredVocab>("vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   ///<summary>A new memory image, which the specification disposes as it ends, unless <see cref="DisposeTheMemoryImageAsync"/> disposes it first.</summary>
   protected IDependencyInjectionContainer ANewMemoryImage()
   {
      var memoryImage = _composition.CloneAndBuild();
      _memoryImages.Add(memoryImage);
      return memoryImage;
   }

   ///<summary>Disposes <paramref name="memoryImage"/>, as its process does as it ends, which releases the tables if it holds them.</summary>
   protected async Task DisposeTheMemoryImageAsync(IDependencyInjectionContainer memoryImage)
   {
      _memoryImages.Remove(memoryImage);
      await memoryImage.StopTheEngineAndDisposeAsync();
   }

   protected IReservedDatabase TheDatabase => _composition.Resolve<IDbPool>().DatabaseFor(DomainDatabase);

   protected static void InUnitOfWorkOf(IDependencyInjectionContainer memoryImage, Action<ITaggregateStoreUpdater> work) =>
      memoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   protected static ITaggregateStoreReader ReaderOf(IDependencyInjectionContainer memoryImage) => memoryImage.RootResolver.Resolve<ITaggregateStoreReader>();

   ///<summary>How many rows the tables hold, as <paramref name="session"/> reads them.</summary>
   protected static async Task<long> RowsIn(DbConnection session, CancellationToken cancellation)
   {
      await using var command = session.CreateCommand();
      command.CommandText = "SELECT COUNT(*) FROM MemoryImageStateStoreTaggregate";
      return Convert.ToInt64(await command.ExecuteScalarAsync(cancellation), CultureInfo.InvariantCulture);
   }

   protected static async Task DeleteEveryRow(DbConnection session, CancellationToken cancellation)
   {
      await using var command = session.CreateCommand();
      command.CommandText = "DELETE FROM MemoryImageStateStoreTaggregate";
      await command.ExecuteNonQueryAsync(cancellation);
   }

   protected static string HolderNamed(string purpose) => $"its lock is held for {purpose}, by process {Environment.ProcessId} (";

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var memoryImage in _memoryImages) await memoryImage.StopTheEngineAndDisposeAsync();
      await _theBatches.StopTheEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   public class when_a_batch_holding_the_tables_counts_their_rows_deletes_them_and_returns_the_count() : Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab(WaitTimeout.Zero)
   {
      long _theCallsResult;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _theCallsResult = await Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Zero, async (session, cancellation) =>
         {
            var rows = await RowsIn(session, cancellation);
            await DeleteEveryRow(session, cancellation);
            return rows;
         });
      }

      [PCT] public void the_call_returns_the_batchs_count_of_the_one_row_of_the_vocab() => _theCallsResult.Must().Be(1L);

      [PCT] public void a_memory_image_declared_to_wait_for_nothing_then_loads_no_vocab() => ReaderOf(ANewMemoryImage()).TryGet<StoredVocab>(VocabId, out _).Must().BeFalse();
   }

   public class while_a_batch_holds_the_tables() : Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab(WaitTimeout.Zero)
   {
      TimeoutException _theMemoryImagesRefusal = null!;
      TimeoutException _theSecondBatchsRefusal = null!;
      bool _theSecondBatchRan;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var holding = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
         var theBatch = Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Zero, async (_, cancellation) => await holding.AwaitPassThroughAsync(cancellation));
         try
         {
            await holding.AwaitQueueLengthEqualToAsync(1);
            _theMemoryImagesRefusal = Invoking(() => ReaderOf(ANewMemoryImage()).TryGet<StoredVocab>(VocabId, out _)).Must().Throw<TimeoutException>().Which;
            _theSecondBatchsRefusal = (await InvokingAsync(async () => await Tables.RunHoldingTheTablesAsync("a second batch", WaitTimeout.Zero, (_, _) =>
                                                                       {
                                                                          _theSecondBatchRan = true;
                                                                          return Task.CompletedTask;
                                                                       }))
                                         .Must().ThrowAsync<TimeoutException>()).Which;
         }
         finally
         {
            holding.Open();
            await theBatch;
         }
      }

      [PCT] public void a_memory_images_first_use_fails_saying_another_holds_the_tables() =>
         _theMemoryImagesRefusal.Message.Must().Contain("The memory image state store kept in the tables of the domain database ").Contain(" is held by another");

      [PCT] public void the_memory_images_refusal_names_the_batchs_purpose_and_its_process() => _theMemoryImagesRefusal.Message.Must().Contain(HolderNamed(Purpose));

      [PCT] public void a_second_batch_declared_to_wait_for_nothing_fails_naming_the_first_batchs_purpose_and_its_process() =>
         _theSecondBatchsRefusal.Message.Must().Contain("which the batch for a second batch waited").Contain(HolderNamed(Purpose));

      [PCT] public void the_second_batch_doesnt_run() => _theSecondBatchRan.Must().BeFalse();
   }

   public class when_a_memory_image_declared_to_wait_ten_seconds_starts_while_a_batch_that_has_deleted_the_rows_holds_the_tables()
      : Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab(WaitTimeout.Seconds(10))
   {
      bool _theMemoryImageLoadedWhileTheBatchHeldTheTables;
      bool _theMemoryImageLoadedTheVocab;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var holding = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
         var loaded = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
         var theBatch = Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Zero, async (session, cancellation) =>
         {
            await DeleteEveryRow(session, cancellation);
            await holding.AwaitPassThroughAsync(cancellation);
         });
         var load = Task.CompletedTask;
         try
         {
            await holding.AwaitQueueLengthEqualToAsync(1);
            var memoryImage = ANewMemoryImage();
            load = Task.RunOnDedicatedThreadAsync(() =>
            {
               _theMemoryImageLoadedTheVocab = ReaderOf(memoryImage).TryGet<StoredVocab>(VocabId, out _);
               loaded.AwaitPassThrough();
            });
            _theMemoryImageLoadedWhileTheBatchHeldTheTables = await loaded.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(300));
         }
         finally
         {
            holding.Open();
            await Task.WhenAll(theBatch, load);
         }
      }

      [PCT] public void the_memory_image_doesnt_load_while_the_batch_holds_the_tables() => _theMemoryImageLoadedWhileTheBatchHeldTheTables.Must().BeFalse();

      [PCT] public void the_memory_image_loads_no_vocab_once_the_batch_has_ended() => _theMemoryImageLoadedTheVocab.Must().BeFalse();
   }

   public class when_a_batch_holding_the_tables_throws() : Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab(WaitTimeout.Seconds(10))
   {
      readonly FailureOfTheBatch _thrown = new();
      Exception _comingOut = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _comingOut = (await InvokingAsync(async () => await Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Zero, (_, _) => throw _thrown)).Must().ThrowAsync<Exception>()).Which;
      }

      [PCT] public void the_batchs_exception_comes_out_of_the_call() => _comingOut.Must().Satisfy(it => ReferenceEquals(it, _thrown));

      [PCT] public void a_memory_image_declared_to_wait_ten_seconds_then_loads_the_vocab() => ReaderOf(ANewMemoryImage()).Get<StoredVocab>(VocabId).Question.Must().Be("taberu");

      sealed class FailureOfTheBatch() : Exception("The batch's own failure.");
   }

   public class when_a_batch_declared_to_wait_for_nothing_would_hold_the_tables_while_a_memory_image_holds_them : Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab
   {
      TimeoutException _refusal = null!;
      bool _theBatchRan;

      protected IDependencyInjectionContainer TheMemoryImage { get; }

      public when_a_batch_declared_to_wait_for_nothing_would_hold_the_tables_while_a_memory_image_holds_them() : base(WaitTimeout.Zero)
      {
         TheMemoryImage = ANewMemoryImage();
      }

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _ = ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId);
         _refusal = (await InvokingAsync(async () => await Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Zero, (_, _) =>
                                                     {
                                                        _theBatchRan = true;
                                                        return Task.CompletedTask;
                                                     }))
                       .Must().ThrowAsync<TimeoutException>()).Which;
      }

      [PCT] public void the_batch_fails_naming_the_memory_image_and_its_process() =>
         _refusal.Message.Must().Contain(HolderNamed("the memory image state store kept in the domain database's tables"));

      [PCT] public void the_batchs_refusal_names_the_domain_database_holding_the_tables_and_its_server_as_a_connection_to_it_names_them() =>
         _refusal.Message.Must().Contain($"kept in the tables of the domain database {TheDatabase.NameOnItsServer()} is held by another, which the batch for {Purpose} waited");

      [PCT] public void the_batch_doesnt_run() => _theBatchRan.Must().BeFalse();

      public class and_a_batch_declared_to_wait_ten_seconds_then_waits_while_the_memory_image_is_disposed : when_a_batch_declared_to_wait_for_nothing_would_hold_the_tables_while_a_memory_image_holds_them
      {
         long _rowsTheBatchCounted;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var theBatch = Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Seconds(10), RowsIn);
            await Task.Delay(TimeSpan.FromMilliseconds(300)); //The batch has begun waiting by then, far more often than not; if not, it takes the free tables later.
            await DisposeTheMemoryImageAsync(TheMemoryImage);
            await theBatch.WaitAsyncDumpingTheProcessOnTimeout(TimeSpan.FromSeconds(10), "the batch waiting for the memory image to release the tables");
            _rowsTheBatchCounted = await theBatch;
         }

         [PCT] public void the_batch_runs_once_the_memory_image_has_released_the_tables_and_counts_the_row_of_the_vocab() => _rowsTheBatchCounted.Must().Be(1L);
      }
   }

   ///<summary>The memory image's database session holding the tables ends, as when the database becomes unreachable from its process, and a<br/>
   /// batch holds them before the memory image has noticed: its keepalive pings the session every 30 seconds.</summary>
   public class when_the_session_holding_the_tables_for_a_memory_image_ends_and_a_batch_then_holds_them : Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab
   {
      readonly IDependencyInjectionContainer _theMemoryImage;
      TransactionAbortedException _theMemoryImagesUnitOfWorkFailure = null!;

      public when_the_session_holding_the_tables_for_a_memory_image_ends_and_a_batch_then_holds_them() : base(WaitTimeout.Zero)
      {
         _theMemoryImage = ANewMemoryImage();
      }

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var lockSession = ConnectionOfADatabaseCommand.During(() => _ = ReaderOf(_theMemoryImage).Get<StoredVocab>(VocabId),
                                                               command => command.Parameters.Contains("LockName") && Equals(command.Parameters["LockName"].Value, TheTablesLock));
         ServerDatabaseSessions.EndTheSessionOf(TheDatabase, lockSession);
         await Tables.RunHoldingTheTablesAsync(Purpose, WaitTimeout.Seconds(10), (_, _) =>
         {
            _theMemoryImagesUnitOfWorkFailure = Invoking(() => InUnitOfWorkOf(_theMemoryImage, store => store.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat")))
                                               .Must().Throw<TransactionAbortedException>().Which;
            return Task.CompletedTask;
         });
      }

      protected override async Task DisposeAsyncInternal()
      {
         //The server ended the memory image's session, so the release of its lock finds the session ended, and the disposal throws nothing.
         await DisposeTheMemoryImageAsync(_theMemoryImage);
         await base.DisposeAsyncInternal();
      }

      [PCT] public void a_unit_of_work_of_the_memory_image_during_the_batch_fails_saying_the_memory_image_lost_its_lock_on_the_tables() =>
         _theMemoryImagesUnitOfWorkFailure.ToString().Must().Contain("lost its lock");
   }
}
