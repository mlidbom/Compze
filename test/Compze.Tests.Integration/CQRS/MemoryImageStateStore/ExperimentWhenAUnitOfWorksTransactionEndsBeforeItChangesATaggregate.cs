using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

//wip: an experiment reproducing the tooling's failure of 2026-12-08, to be replaced by the specification of the fix.
public class ExperimentWhenAUnitOfWorksTransactionEndsBeforeItChangesATaggregate : UniversalTestBase
{
   readonly IDependencyInjectionContainer _store;
   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-experiment", Guid.NewGuid().ToString("N")));

   public ExperimentWhenAUnitOfWorksTransactionEndsBeforeItChangesATaggregate()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store =>
         store.Taggregate(dependencies => new StoredVocab(dependencies))
              .StoredInJsonFiles(_folder, files => files.OnAFileSystemInMemory().FolderOf<StoredVocab>("vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
   }

   protected override async Task DisposeAsyncInternal() => await _store.DisposeAsync();

   ITaggregateStoreReader Reader => _store.RootResolver.Resolve<ITaggregateStoreReader>();

   static void WaitUntilTheTransactionHasEnded()
   {
      var ended = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "ended");
      Transaction.Current!.TransactionCompleted += (_, _) => ended.AwaitPassThrough();
      ended.AwaitPassedThroughCountEqualTo(1);
   }

   [PCT] public void rolled_back_as_the_timeout_timer_does_then_creating_a_vocab()
   {
      var thrown = Invoking(() => _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var updater = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         Transaction.Current!.Rollback(new TimeoutException("The transaction's timeout passed before it completed."));
         StoredVocab.Create(updater, EntityId.New(), "taberu");
      })).Must().Throw<Exception>().Which;
      Console.WriteLine($"THROWN: {thrown}");
      thrown.Message.Must().Be("print it");
   }

   [PCT] public void created_a_vocab_rolled_back_then_reading_it()
   {
      var id = EntityId.New();
      var found = true;
      Invoking(() => _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var updater = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         StoredVocab.Create(updater, id, "taberu");
         Transaction.Current!.Rollback(new TimeoutException("The transaction's timeout passed before it completed."));
         found = Reader.TryGet<StoredVocab>(id, out _);
      })).Must().Throw<Exception>();
      found.Must().Be(true);
   }

   //Lowers the process-wide maximum, so run it filtered alone.
   [PCT] public void dotnets_own_timeout_then_creating_a_vocab()
   {
      TransactionManager.MaximumTimeout = TimeSpan.FromSeconds(1);
      var thrown = Invoking(() => _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var updater = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         WaitUntilTheTransactionHasEnded();
         Console.WriteLine($"CURRENT AFTER TIMEOUT: {Transaction.Current?.TransactionInformation.Status}");
         StoredVocab.Create(updater, EntityId.New(), "taberu");
      })).Must().Throw<Exception>().Which;
      Console.WriteLine($"THROWN: {thrown}");
      thrown.Message.Must().Be("print it");
   }
}
