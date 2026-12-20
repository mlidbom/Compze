using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>The outbox's forgetting: deletes, on a thread of its own, what each receiver has received that no delivery's declared<br/>
   /// predecessor can need any more (<see cref="ITessageStorage.ForgetWhatNoPredecessorNeedsAsync"/>), in passes at least<br/>
   /// <see cref="LeastTimeBetweenPasses"/> apart. A delivery stream that has marked a batch received has it forget for the batch's<br/>
   /// receiver, so the stream, which waits for the marking, waits for no more than the marking.</summary>
   ///<remarks>The storage finds everything forgettable each time it forgets for a receiver, so what is left when the forgetting<br/>
   /// stops is forgotten after the receiver's next acknowledgement, in this process or the endpoint's next. A failure is a failure<br/>
   /// of the endpoint's own storage, and fatal, as the numbering's is.</remarks>
   internal sealed class Forgetting : IDisposable
   {
      //performance: On threadripper's durable MySQL, delivery with the forgetting measured up to a fifth slower than without it
      //   in two of the seven throughput scenarios: one tevent after another, and ten at once in order per key. Not explained:
      //   a guess is that deleting a tessage row has InnoDB check the dispatching rows' foreign key, and lock where such rows
      //   would be, which inserts of new rows wait for. dev_docs/measurements/deleting-handled-tessages-at-once-or-keeping-them.md,
      //   section 6, has the numbers. Magnus, 2026-12-20: "Fine tuning performance on MySql can wait."

      ///<summary>The most received tessages one forgetting for a receiver forgets. Forgetting that many has it forget for the receiver<br/>
      /// again, in the next pass.</summary>
      const int MostAtOnce = 500;

      ///<summary>The least time between two passes of the forgetting. What the acknowledgements in between leave, the next pass forgets<br/>
      /// in one transaction for each receiver. So under load the forgetting commits about once a second: a commit for each<br/>
      /// acknowledgement slowed delivery on MySQL by up to a fifth, since each of its commits waits for the disk.</summary>
      static readonly TimeSpan LeastTimeBetweenPasses = TimeSpan.FromSeconds(1);

      readonly ITessageStorage _storage;
      readonly ITaskRunner _taskRunner;
      readonly TimeProvider _clock;
      readonly IThreadShared<Receivers> _receivers = IThreadShared.New(new Receivers());
      readonly AutoResetEvent _wake = new(false);
      readonly CancellationTokenSource _stopping = new();
      Task? _loop;

      sealed class Receivers
      {
         internal readonly HashSet<EndpointId> ToForgetFor = [];
         internal bool HaveStopped;
      }

      internal Forgetting(ITessageStorage storage, ITaskRunner taskRunner, TimeProvider clock)
      {
         _storage = storage;
         _taskRunner = taskRunner;
         _clock = clock;
      }

      internal void Start()
      {
         State.Assert(_loop == null);
         _loop = _taskRunner.RunOnNamedThreadAsync("OutboxForgetting", Loop, ThreadPriority.BelowNormal);
      }

      ///<summary>Has the forgetting forget for <paramref name="receiverId"/>, which has acknowledged tessages that the outbox has<br/>
      /// marked received. Once the forgetting has stopped, they wait for the receiver's next acknowledgement.</summary>
      internal void Forget(EndpointId receiverId)
      {
         if(_receivers.Locked(it =>
         {
            if(it.HaveStopped) return false;
            it.ToForgetFor.Add(receiverId);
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
               foreach(var receiverId in _receivers.Locked(TakeTheReceivers))
               {
                  _stopping.Token.ThrowIfCancellationRequested();
                  ForgetFor(receiverId);
               }
               OnItsThread(Task.Delay(LeastTimeBetweenPasses, _clock, _stopping.Token));
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}

         static IReadOnlyList<EndpointId> TakeTheReceivers(Receivers receivers)
         {
            var taken = receivers.ToForgetFor.ToList();
            receivers.ToForgetFor.Clear();
            return taken;
         }
      }

      ///<summary>Forgets for <paramref name="receiverId"/>, to the end, also when the forgetting is stopped meanwhile: it is short, and a<br/>
      /// cancelled command fails as the server's error on some engines, such as SQL Server's, which would be taken for a failure.</summary>
      void ForgetFor(EndpointId receiverId)
      {
         if(OnItsThread(_storage.ForgetWhatNoPredecessorNeedsAsync(receiverId, MostAtOnce, CancellationToken.None)) == MostAtOnce) Forget(receiverId);
      }

#pragma warning disable VSTHRD002 // On the forgetting's own thread (RunOnNamedThreadAsync): the waits hold no thread-pool thread.
      static void OnItsThread(Task task) => task.GetAwaiter().GetResult();
      static TResult OnItsThread<TResult>(Task<TResult> task) => task.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002

      ///<summary>Stops the forgetting, once the forgetting for a receiver under way, if any, has ended: it is never cancelled.</summary>
      internal async Task StopAsync()
      {
         _receivers.Locked(it => it.HaveStopped = true);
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
