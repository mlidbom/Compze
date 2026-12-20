using Compze.Threading.Tasks;
using System.Diagnostics;
using System.Data.Common;
using System.Transactions;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using Compze.Internals.TransactionsBX;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.Sql;
using System.Globalization;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image of a store persisting vocabs in the tables of a domain database of the current test's persistence layer, which has added a<br/>
/// vocab, and so has loaded, and holds the tables, when a second memory image starts on the database: each a container of its own, as each<br/>
/// process is. The store is declared to wait for another memory image to release the storage as long as each nested class says.</summary>
public abstract class Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables : UniversalTestBase
{

   ///<summary>The container each memory image is a clone of: clones share its database of the test database pool. It never uses the store itself.</summary>
   readonly IDependencyInjectionContainer _composition;

   const string DomainDatabase = "memory-images-holding-the-tables";

   readonly DbConnection? _firstLockConnection;
   bool _isFirstImageDisposed;

   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   protected IDependencyInjectionContainer FirstImage { get; }

   protected IDependencyInjectionContainer SecondImage { get; }

   protected Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables(WaitTimeout storageLockTimeout, bool captureFirstLockConnection = false)
   {
      _composition = BuildComposition(storageLockTimeout);
      FirstImage = _composition.CloneAndBuild();
      if(captureFirstLockConnection)
         _firstLockConnection = ConnectionOfADatabaseCommand.During(AddVocab, command =>
            command.Parameters.Contains("LockName") && Equals(command.Parameters["LockName"].Value, "Compze.Teventive.MemoryImageStateStore"));
      else AddVocab();
      SecondImage = _composition.CloneAndBuild();

      void AddVocab() => RunInUnitOfWork(FirstImage, taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
   }

   static IDependencyInjectionContainer BuildComposition(WaitTimeout storageLockTimeout)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterTestDomainDatabaseWithMemoryImageSqlLayer(DomainDatabase);
      builder.Registrar.MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                           .WaitingForAnotherMemoryImageToReleaseTheStorage(storageLockTimeout)
                                                           .StoreInDomainDatabase());
      builder.Registrar.LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   protected static void RunInUnitOfWork(IDependencyInjectionContainer memoryImage, Action<ITaggregateStoreUpdater> work) =>
      memoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   protected static ITaggregateStoreReader GetReader(IDependencyInjectionContainer memoryImage) => memoryImage.RootResolver.Resolve<ITaggregateStoreReader>();

   ///<summary>Disposes the first memory image, as its process does as it ends, which releases the tables.</summary>
   protected async Task DisposeFirstImageAsync()
   {
      await FirstImage.StopTheEngineAndDisposeAsync();
      _isFirstImageDisposed = true;
   }

   ///<summary>Disposes the first memory image while a unit of work of it still runs, as a host whose stop of the engine timed out<br/>
   /// disposes its container: the running engine rejects disposal, and the container disposes the store, which releases the<br/>
   /// tables, all the same.</summary>
   protected async Task DisposeFirstImageWithRunningEngineAsync()
   {
      _isFirstImageDisposed = true;
      (await InvokingAsync(() => FirstImage.DisposeAsync().AsTask()).Must().ThrowAsync<Exception>()).Which.ToString().Must().Contain("was disposed before it had stopped");
   }

   protected static string ExpectedLockHolderDescription => $"held for the memory image state store with its storage in the domain database's tables, by process {Environment.ProcessId} (";

   ///<summary>The domain database the tables are in, and its server, as a connection to it names them.</summary>
   protected string DatabaseDescription => _composition.Resolve<IDbPool>().DatabaseFor(DomainDatabase).NameOnItsServer();

   protected override async Task DisposeAsyncInternal()
   {
      await SecondImage.StopTheEngineAndDisposeAsync();
      if(!_isFirstImageDisposed) await FirstImage.StopTheEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   public class when_measuring_single_row_commits() : Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables(WaitTimeout.Zero)
   {
      [PCT] public void commits_per_second()
      {
         var report = Environment.GetEnvironmentVariable("TAGGREGATE_STORE_MEASUREMENT_FILE");
         if(report == null) return;

         for(var iteration = 0; iteration < 100; iteration++) Commit(iteration);
         const int measured = 1000;
         var timer = Stopwatch.StartNew();
         for(var iteration = 0; iteration < measured; iteration++) Commit(iteration);
         timer.Stop();
         File.AppendAllLines(report, [FormattableString.Invariant($"{TestEnv.SqlLayer} {measured / timer.Elapsed.TotalSeconds:F0} commits/s ({measured} commits, {timer.Elapsed.TotalSeconds:F3} s)")]);

         void Commit(int iteration) => RunInUnitOfWork(FirstImage, store => store.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning(iteration.ToString(CultureInfo.InvariantCulture)));
      }
   }

   public class when_the_database_session_holding_the_tables_ends() : Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables(WaitTimeout.Seconds(10), captureFirstLockConnection: true)
   {
      void EndLockSession() =>
         ServerDatabaseSessions.EndTheSessionOf(_composition.Resolve<IDbPool>().DatabaseFor(DomainDatabase), _firstLockConnection!);

      protected override async Task DisposeAsyncInternal()
      {
         //The server ended the first's session, so the release of its lock finds the session ended, and the disposal throws nothing.
         await DisposeFirstImageAsync();
         await base.DisposeAsyncInternal();
      }

      [PCT] public async Task handover_waits_for_an_admitted_write_and_loads_its_commit()
      {
         var prepared = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
         var loadStarted = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
         var loaded = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
         var writer = Task.RunOnDedicatedThreadAsync(() => RunInUnitOfWork(FirstImage, store =>
         {
            store.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
            new VolatileLambdaTransactionParticipant(onPrepare: () => prepared.AwaitPassThrough()).EnsureEnlistedInAnyAmbientTransaction();
         }));

         string? meaning = null;
         Task load = Task.CompletedTask;
         try
         {
            await prepared.AwaitQueueLengthEqualToAsync(1);
            EndLockSession();
            load = Task.RunOnDedicatedThreadAsync(() =>
            {
               loadStarted.AwaitPassThrough();
               meaning = GetReader(SecondImage).Get<StoredVocab>(VocabId).Meaning;
               loaded.AwaitPassThrough();
            });
            await loadStarted.AwaitPassedThroughCountEqualToAsync(1);
            (await loaded.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(300))).Must().BeFalse();
         }
         finally
         {
            prepared.Open();
            await Task.WhenAll(writer, load);
         }
         meaning.Must().Be("to eat");
      }

      [PCT] public async Task after_handover_only_the_successor_can_commit()
      {
         EndLockSession();
         RunInUnitOfWork(SecondImage, store => store.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat"));
         var otherId = new EntityId(Guid.NewGuid());
         Invoking(() => RunInUnitOfWork(FirstImage, store => StoredVocab.Create(store, otherId, "nomu")))
           .Must().Throw<TransactionAbortedException>().Which.ToString().Must().Contain("lost its lock");
         Invoking(() => RunInUnitOfWork(FirstImage, store => store.GetForUpdate<StoredVocab>(VocabId).Delete()))
           .Must().Throw<TransactionAbortedException>().Which.ToString().Must().Contain("lost its lock");
         Invoking(() => FirstImage.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage())
           .Must().Throw<Exception>().Which.ToString().Must().Contain("lost its lock");
         await SecondImage.StopTheEngineAndDisposeAsync();
         await _composition.CloneAndBuild().UseThenStopTheEngineAndDisposeAsync(fresh =>
         {
            GetReader(fresh).Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
            GetReader(fresh).TryGet<StoredVocab>(otherId, out _).Must().BeFalse();
         });
      }
   }

   public class and_the_second_is_declared_to_wait_for_nothing : Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables
   {
      readonly TimeoutException _lockTimeout;

      public and_the_second_is_declared_to_wait_for_nothing() : base(WaitTimeout.Zero) =>
         _lockTimeout = Invoking(() => GetReader(SecondImage).TryGet<StoredVocab>(VocabId, out _)).Must().Throw<TimeoutException>().Which;

      [PCT] public void the_seconds_first_use_fails_saying_another_holds_the_tables() =>
         _lockTimeout.Message.Must().Contain("The memory image state store with its storage in the tables of the domain database ").Contain(" is held by another");

      [PCT] public void the_rejection_names_the_domain_database_holding_the_tables_and_its_server_as_a_connection_to_it_names_them() =>
         _lockTimeout.Message.Must().Contain($"with its storage in the tables of the domain database {DatabaseDescription} is held by another");

      [PCT] public void the_rejection_names_the_process_holding_the_tables_its_machine_and_since_when() =>
         _lockTimeout.Message.Must().Contain(ExpectedLockHolderDescription).Contain($") on {Environment.MachineName}, since ");

      [PCT] public void the_rejection_says_how_to_have_a_memory_image_wait_for_the_holder() =>
         _lockTimeout.Message.Must().Contain(nameof(MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage));

      public class and_a_unit_of_work_of_the_first_then_changes_the_vocabs_meaning : and_the_second_is_declared_to_wait_for_nothing
      {
         public and_a_unit_of_work_of_the_first_then_changes_the_vocabs_meaning() =>
            RunInUnitOfWork(FirstImage, taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat"));

         [PCT] public void the_first_reads_the_new_meaning() => GetReader(FirstImage).Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      }

      public class and_the_first_is_then_disposed : and_the_second_is_declared_to_wait_for_nothing
      {
         protected override Task InitializeAsyncInternal() => DisposeFirstImageAsync();

         [PCT] public void the_seconds_next_use_loads_the_vocab_the_first_added() => GetReader(SecondImage).Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
      }

      ///<summary>A unit of work of the first changes the vocab's meaning, and the first is disposed before the unit of work commits, as a host<br/>
      /// whose stop of the engine timed out disposes its container while work still runs. The second then holds the tables, and a unit of work of it changes the meaning too,<br/>
      /// before the first's unit of work commits.</summary>
      public class and_a_unit_of_work_of_the_first_changing_the_vocab_commits_after_the_first_is_disposed_and_the_second_has_changed_it : and_the_second_is_declared_to_wait_for_nothing
      {
         TransactionAbortedException _firstCommitFailure = null!;
         ChangesFoundInStorage _secondImageReload = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _firstCommitFailure = (await InvokingAsync(() => FirstImage.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
            {
               (await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(VocabId)).ChangeMeaning("to eat");
               await DisposeFirstImageWithRunningEngineAsync();
               TransactionScopeBX.SuppressAmbient(() => RunInUnitOfWork(SecondImage, secondUpdater => secondUpdater.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to drink")));
            })).Must().ThrowAsync<TransactionAbortedException>()).Which;
            _secondImageReload = SecondImage.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
         }

         [PCT] public void the_first_units_of_work_rolls_back_because_its_store_is_disposed() =>
            _firstCommitFailure.Message.Must().Contain("The memory image state store with its storage in the domain database's tables is disposed");

         [PCT] public void a_reload_of_the_second_finds_no_taggregate_changed() => _secondImageReload.Changed.Must().BeEmpty();

         [PCT] public void after_a_reload_the_second_reads_the_meaning_it_gave() => GetReader(SecondImage).Get<StoredVocab>(VocabId).Meaning.Must().Be("to drink");
      }

      ///<summary>The host disposes its container without waiting for the engine to stop. The write is prepared,
      /// and the transaction cannot commit until the second memory image tries to take the storage again.</summary>
      public class and_the_first_is_disposed_with_its_engine_still_running_while_its_write_is_prepared : and_the_second_is_declared_to_wait_for_nothing
      {
         TimeoutException _lockTimeoutDuringDisposal = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _lockTimeoutDuringDisposal = await PreparedWriteDisposal.DisposeWithRunningEngineAsync(
               FirstImage, SecondImage, VocabId, DisposeFirstImageWithRunningEngineAsync);
         }

         [PCT] public void the_first_still_holds_the_storage_until_its_write_commits() =>
            _lockTimeoutDuringDisposal.Message.Must().Contain(ExpectedLockHolderDescription);

         [PCT] public void the_second_loads_the_meaning_the_unit_of_work_gave() => GetReader(SecondImage).Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      }

      ///<summary>The first memory image initiates engine shutdown after the write prepares. Its container finishes
      /// disposing after commit, before the unit of work returns.</summary>
      public class and_the_first_is_disposed_while_a_unit_of_work_of_it_changing_the_vocab_commits : and_the_second_is_declared_to_wait_for_nothing
      {
         bool _isDisposalCompleteBeforeCommit;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _isDisposalCompleteBeforeCommit = await PreparedWriteDisposal.IsShutdownCompleteBeforeCommitAsync(FirstImage, VocabId, DisposeFirstImageAsync);
         }

         [PCT] public void the_disposal_ends_only_once_the_unit_of_work_has_committed() => _isDisposalCompleteBeforeCommit.Must().BeFalse();

         [PCT] public void the_second_loads_the_meaning_the_unit_of_work_gave() => GetReader(SecondImage).Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      }
   }

   public class and_the_second_is_declared_to_wait_half_a_second : Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables
   {
      readonly TimeoutException _lockTimeout;
      readonly TimeSpan _lockWaitDuration;

      public and_the_second_is_declared_to_wait_half_a_second() : base(WaitTimeout.Milliseconds(500))
      {
         var waiting = Stopwatch.StartNew();
         _lockTimeout = Invoking(() => GetReader(SecondImage).TryGet<StoredVocab>(VocabId, out _)).Must().Throw<TimeoutException>().Which;
         _lockWaitDuration = waiting.Elapsed;
      }

      [PCT] public void the_seconds_first_use_fails_once_the_half_second_has_passed() => _lockWaitDuration.Must().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(500));

      [PCT] public void the_rejection_says_how_long_it_waited_and_names_the_process_holding_the_tables() =>
         _lockTimeout.Message.Must().Contain($"which this one waited {TimeSpan.FromMilliseconds(500)} for to release it").Contain(ExpectedLockHolderDescription);
   }

   public class and_the_second_is_declared_to_wait_ten_seconds_and_the_first_is_disposed_while_it_waits : Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables
   {
      string? _secondImageQuestion;

      public and_the_second_is_declared_to_wait_ten_seconds_and_the_first_is_disposed_while_it_waits() : base(WaitTimeout.Seconds(10)) {}

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var secondImageFirstUse = Task.RunOnDedicatedThreadAsync(() => _secondImageQuestion = GetReader(SecondImage).Get<StoredVocab>(VocabId).Question);
         await Task.Delay(TimeSpan.FromMilliseconds(300)); //The second has begun waiting by then, far more often than not; if not, it takes the free tables later.
         await DisposeFirstImageAsync();
         await secondImageFirstUse.WaitAsyncDumpingTheProcessOnTimeout(TimeSpan.FromSeconds(10), "the second memory image's first use, waiting for the first to release the tables");
      }

      [PCT] public void the_second_loads_the_vocab_the_first_added() => _secondImageQuestion.Must().Be("taberu");
   }
}
