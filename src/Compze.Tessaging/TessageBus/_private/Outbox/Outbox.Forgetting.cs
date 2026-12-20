using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>The outbox's forgetting: deletes, on a thread of its own, what each receiver has received that no delivery's declared<br/>
   /// predecessor can need any more (<see cref="ITessageStorage.ForgetWhatNoPredecessorNeedsAsync"/>). A delivery stream that has<br/>
   /// marked a batch received has it forget for the batch's receiver, so the stream, which waits for the marking, waits for no<br/>
   /// more than the marking.</summary>
   ///<remarks>The storage finds everything forgettable each time it forgets for a receiver, so what is left when the forgetting<br/>
   /// stops is forgotten after the receiver's next acknowledgement, in this process or the endpoint's next. A failure is a failure<br/>
   /// of the endpoint's own storage, and fatal, as the numbering's is.</remarks>
   internal sealed class Forgetting : IDisposable
   {
      ///<summary>The most received tessages one forgetting for a receiver forgets. Forgetting that many has it forget for the receiver<br/>
      /// again at once.</summary>
      const int MostAtOnce = 500;

      readonly ITessageStorage _storage;
      readonly ITaskRunner _taskRunner;
      readonly IThreadShared<Receivers> _receivers = IThreadShared.New(new Receivers());
      readonly AutoResetEvent _wake = new(false);
      readonly CancellationTokenSource _stopping = new();
      Task? _loop;

      sealed class Receivers
      {
         internal readonly HashSet<EndpointId> ToForgetFor = [];
         internal bool HaveStopped;
      }

      internal Forgetting(ITessageStorage storage, ITaskRunner taskRunner)
      {
         _storage = storage;
         _taskRunner = taskRunner;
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
               foreach(var receiverId in _receivers.Locked(TakeTheReceivers)) ForgetFor(receiverId);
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

      void ForgetFor(EndpointId receiverId)
      {
#pragma warning disable VSTHRD002 // On the forgetting's own thread (RunOnNamedThreadAsync): the wait holds no thread-pool thread.
         var forgotten = _storage.ForgetWhatNoPredecessorNeedsAsync(receiverId, MostAtOnce, _stopping.Token).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
         if(forgotten == MostAtOnce) Forget(receiverId);
      }

      ///<summary>Stops the forgetting, once the forgetting for a receiver under way, if any, has ended.</summary>
      internal async Task StopAsync()
      {
         _receivers.Locked(it => it.HaveStopped = true);
         await _stopping.CancelAsync().caf();
         if(_loop != null) await _loop.caf();
      }

      public void Dispose()
      {
         _wake.Dispose();
         _stopping.Dispose();
      }
   }
}
