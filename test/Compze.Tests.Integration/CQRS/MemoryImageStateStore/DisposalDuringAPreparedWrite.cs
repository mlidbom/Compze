using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Must;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Teventive.TaggregateStores;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

static class DisposalDuringAPreparedWrite
{
   ///<summary>Starts an orderly shutdown after prepare. Holds the scope open in the final completion callback
   /// until shutdown has finished, so the scope always ends after its container.</summary>
   internal static async Task<bool> DidShutdownEndBeforeCommitAsync(
      IDependencyInjectionContainer first, EntityId vocabId, Func<Task> stopTheEngineAndDispose)
   {
      var prepared = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var stillInScope = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var writer = ChangeMeaningAsync(first, vocabId, prepared, onCompleted: () => stillInScope.AwaitPassThrough());
      try
      {
         await prepared.AwaitQueueLengthEqualToAsync(1);
         var shutdown = stopTheEngineAndDispose();
         var endedBeforeCommit = shutdown.IsCompleted;
         prepared.Open();
         await shutdown.WaitAsyncDumpingTheProcessOnTimeout(TimeSpan.FromSeconds(10), "the engine stopping and its container disposing after commit");
         return endedBeforeCommit;
      }
      finally
      {
         prepared.Open();
         stillInScope.Open();
         await writer;
      }
   }

   ///<summary>Holds the transaction between prepare and commit. Once the first memory image refuses reads, the second
   /// must still find the storage locked. Returns that refusal after the write commits and disposal finishes.</summary>
   internal static async Task<TimeoutException> DisposeWithoutStoppingTheEngineAsync(
      IDependencyInjectionContainer first, IDependencyInjectionContainer second, EntityId vocabId, Func<Task> disposeTheFirstWhileItsEngineRuns)
   {
      var reader = first.RootResolver.Resolve<ITaggregateStoreReader>();
      var prepared = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var writer = ChangeMeaningAsync(first, vocabId, prepared);

      Task disposal = Task.CompletedTask;
      try
      {
         await prepared.AwaitQueueLengthEqualToAsync(1);
         disposal = disposeTheFirstWhileItsEngineRuns();
         await AwaitRefusalOfNewReadsAsync(reader, vocabId);
         var successor = second.RootResolver.Resolve<ITaggregateStoreReader>();
         var refusal = Invoking(() => successor.Get<StoredVocab>(vocabId)).Must().Throw<TimeoutException>().Which;
         disposal.IsCompleted.Must().BeFalse();
         return refusal;
      }
      finally
      {
         prepared.Open();
         await Task.WhenAll(ExpectTheEngineToReportTheUnobservableTeventAsync(writer), disposal)
                   .WaitAsyncDumpingTheProcessOnTimeout(TimeSpan.FromSeconds(10), "the prepared write and the disposal waiting for it");
      }
   }

   static Task ChangeMeaningAsync(IDependencyInjectionContainer first, EntityId vocabId, IThreadGate prepared, Action? onCompleted = null) =>
      Task.RunOnDedicatedThreadAsync(() => first.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(vocabId).ChangeMeaning("to eat");
         new VolatileLambdaTransactionParticipant(onPrepare: () => prepared.AwaitPassThrough()).EnsureEnlistedInAnyAmbientTransaction();
         if(onCompleted != null) unitOfWork.OnCompleted(onCompleted);
      }));

   static async Task ExpectTheEngineToReportTheUnobservableTeventAsync(Task writer) =>
      (await InvokingAsync(() => writer).Must().ThrowAsync<InvalidOperationException>()).Which.Message
         .Must().Contain("no observer will observe").Contain(nameof(StoredVocabMeaningChanged));

   static async Task AwaitRefusalOfNewReadsAsync(ITaggregateStoreReader reader, EntityId vocabId)
   {
      using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
      while(true)
      {
         try { reader.Get<StoredVocab>(vocabId); }
         catch(InvalidOperationException refusal) when(refusal.Message.Contains("The memory image state store is disposed", StringComparison.Ordinal)) { return; }
         await Task.Delay(TimeSpan.FromMilliseconds(10), deadline.Token);
      }
   }
}
