using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>Deletes received tessages on a dedicated thread, preserving required predecessors<br/>
   /// (<see cref="ITessageStorage.DeleteReceivedTessagesExceptRequiredPredecessorsAsync"/>). A delivery stream waits for<br/>
   /// storage to mark its batch as received, then requests cleanup for the receiver without waiting for deletion.</summary>
   ///<remarks>Each pass checks all eligible rows for the receiver. If cleanup stops with rows pending, the receiver's next<br/>
   /// acknowledgement schedules another pass, even after a restart. A storage failure is fatal to the endpoint.</remarks>
   internal sealed class Cleanup : IDisposable
   {
      //performance: On threadripper's durable MySQL, delivery with cleanup measured up to a fifth slower than without it
      //   in two of the seven throughput scenarios: one tevent after another, and ten at once in order per key. Not explained:
      //   a guess is that deleting a tessage row has InnoDB check the dispatching rows' foreign key, and lock where such rows
      //   would be, which inserts of new rows wait for. dev_docs/measurements/deleting-handled-tessages-at-once-or-keeping-them.md,
      //   section 6, has the numbers. Magnus, 2026-12-20: "Fine tuning performance on MySql can wait."

      ///<summary>Maximum deletions per receiver in one pass. A full batch schedules the receiver for the next pass.</summary>
      const int MaxTessagesPerReceiverPerPass = 500;

      ///<summary>Minimum interval between cleanup passes. Each pass combines acknowledgements into one transaction per<br/>
      /// receiver. Committing each acknowledgement separately slowed delivery on MySQL by up to a fifth because each<br/>
      /// commit waits for the disk.</summary>
      static readonly TimeSpan MinPassInterval = TimeSpan.FromSeconds(1);

      readonly ITessageStorage _storage;
      readonly ITaskRunner _taskRunner;
      readonly TimeProvider _clock;
      readonly IThreadShared<Receivers> _receivers = IThreadShared.New(new Receivers());
      readonly AutoResetEvent _wake = new(false);
      readonly CancellationTokenSource _stopping = new();
      Task? _loop;

      sealed class Receivers
      {
         internal readonly HashSet<EndpointId> PendingReceiverIds = [];
         internal bool IsStopped;
      }

      internal Cleanup(ITessageStorage storage, ITaskRunner taskRunner, TimeProvider clock)
      {
         _storage = storage;
         _taskRunner = taskRunner;
         _clock = clock;
      }

      internal void Start()
      {
         State.Assert(_loop == null);
         _loop = _taskRunner.RunOnNamedThreadAsync("OutboxCleanup", Loop, ThreadPriority.BelowNormal);
      }

      ///<summary>Schedules cleanup for <paramref name="receiverId"/> after the outbox marks a batch as received.<br/>
      /// If cleanup has stopped, the rows await the receiver's next acknowledgement.</summary>
      internal void RequestCleanup(EndpointId receiverId)
      {
         if(_receivers.Locked(it =>
         {
            if(it.IsStopped) return false;
            it.PendingReceiverIds.Add(receiverId);
            return true;
         })) _wake.Set();
      }

      void Loop()
      {
         try
         {
            while(true)
            {
               WaitHandle.WaitAny([_wake, _stopping.Token.WaitHandle]);
               _stopping.Token.ThrowIfCancellationRequested();
               foreach(var receiverId in _receivers.Locked(DrainPendingReceiverIds))
               {
                  _stopping.Token.ThrowIfCancellationRequested();
                  CleanUpReceiver(receiverId);
               }
               WaitOnCleanupThread(Task.Delay(MinPassInterval, _clock, _stopping.Token));
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}

         static IReadOnlyList<EndpointId> DrainPendingReceiverIds(Receivers receivers)
         {
            var receiverIds = receivers.PendingReceiverIds.ToList();
            receivers.PendingReceiverIds.Clear();
            return receiverIds;
         }
      }

      ///<summary>Completes one batch for <paramref name="receiverId"/> even during shutdown. Some engines report command<br/>
      /// cancellation as a server error, which the endpoint would treat as fatal.</summary>
      void CleanUpReceiver(EndpointId receiverId)
      {
         if(WaitOnCleanupThread(_storage.DeleteReceivedTessagesExceptRequiredPredecessorsAsync(receiverId, MaxTessagesPerReceiverPerPass, CancellationToken.None)) == MaxTessagesPerReceiverPerPass) RequestCleanup(receiverId);
      }

#pragma warning disable VSTHRD002 // Waiting on the dedicated cleanup thread blocks no thread-pool thread.
      static void WaitOnCleanupThread(Task task) => task.GetAwaiter().GetResult();
      static TResult WaitOnCleanupThread<TResult>(Task<TResult> task) => task.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002

      ///<summary>Stops cleanup after the current receiver's batch completes.</summary>
      internal async Task StopAsync()
      {
         _receivers.Locked(it => it.IsStopped = true);
         await _stopping.CancelAsync().caf();
         if(_loop != null) await _loop.caf();
      }

      public void Dispose()
      {
         State.Assert(_loop is null or { IsCompleted: true });
         _wake.Dispose();
         _stopping.Dispose();
      }
   }
}
