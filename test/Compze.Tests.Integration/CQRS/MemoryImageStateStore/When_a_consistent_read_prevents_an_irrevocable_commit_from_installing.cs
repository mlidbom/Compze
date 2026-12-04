using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Threading;
using Compze.Threading.Testing;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class When_a_consistent_read_prevents_an_irrevocable_commit_from_installing : Given_a_memory_image_state_store_with_an_index_by_question
{
   const string ChildProcess = "COMPZE_TEST_HOLD_CONSISTENT_READ_PAST_LOCK_TIMEOUT";

   ///<summary>Exercises the real production lock timeout and terminates a child process. Run explicitly because the timeout is two minutes.</summary>
   [PCT(Explicit = true)] public async Task the_process_stops_with_the_installation_lock_diagnostic()
   {
      var output = await ExplicitTestInAChildProcess.RunAsync(GetType(), nameof(hold_the_consistent_read_in_the_child_process),
                                                             LockTimeout.Default.Value + TimeSpan.FromMinutes(1),
                                                             new Dictionary<string, string> { [ChildProcess] = "yes" });
      output.Must().Contain("timed out installing an irrevocable commit");
      output.Must().Contain("TakeMonitorLockTimeoutException");
   }

   [PCT(Explicit = true)] public async Task hold_the_consistent_read_in_the_child_process()
   {
      if(Environment.GetEnvironmentVariable(ChildProcess) != "yes") return;
      var readStarted = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      var holdingTheRead = IThreadGate.NewClosed(WaitTimeout.Infinite);
      var reading = TaskCE.RunOnDedicatedThreadAsync(() => MemoryImage.ConsistentRead(() =>
      {
         readStarted.AwaitPassThrough();
         holdingTheRead.AwaitPassThrough();
         return VocabId;
      }));
      try
      {
         await readStarted.AwaitPassedThroughCountEqualToAsync(1);
         InUnitOfWorkWithItsUpdater(updater => updater.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("kuu"));
      } finally
      {
         holdingTheRead.Open();
         await reading;
      }
   }
}
