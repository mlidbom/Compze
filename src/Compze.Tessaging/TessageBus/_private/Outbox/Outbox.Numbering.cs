using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>The outbox's numbering: gives the rows that units of work committed with no sequence number their numbers in their<br/>
   /// receivers' delivery streams, round by round, in the order the rows were written, and hands each live stream the tessages it<br/>
   /// numbered for the stream's receiver. A unit of work's commit has a round run, as does a stream that starts.</summary>
   ///<remarks>Units of work write their rows with no number, so none holds a lock that another waits for: units of work that publish<br/>
   /// to the same receiver commit side by side. The rounds give each stream its order: a unit of work that committed before another<br/>
   /// wrote its rows comes before it, and every receiver gets the tessages it shares with another in the same relative order. See<br/>
   /// <see cref="ITessageStorage.NumberTheCommittedAsync"/>.<br/>
   /// The rounds run on a thread of their own, one at a time. A failure of a round is a failure of the endpoint's own storage, and<br/>
   /// fatal, as it is to a delivery stream. What a round was due for when the numbering stops waits for the endpoint's next start,<br/>
   /// whose first stream to start has a round run.</remarks>
   internal sealed class Numbering : IDisposable
   {
      ///<summary>The most dispatching rows one round numbers. A round that numbers this many has another run at once.</summary>
      const int MostInARound = 500;

      readonly ITessageStorage _storage;
      readonly ITessagesInFlightTracker _tessagesInFlightTracker;
      readonly ITaskRunner _taskRunner;
      readonly IThreadShared<Rounds> _rounds = IThreadShared.New(new Rounds());
      readonly AutoResetEvent _wake = new(false);
      readonly CancellationTokenSource _stopping = new();
      Task? _loop;

      sealed class Rounds
      {
         ///<summary>Whether something was committed, or a stream started, since the last round began: one more round is due, and the<br/>
         /// tessages-in-flight tracker counts it.</summary>
         internal bool OneIsDue;
         internal bool HaveStopped;
         internal readonly Dictionary<EndpointId, TessagingConnection.ExactlyOnceDeliveryStream> Streams = [];
      }

      internal Numbering(ITessageStorage storage, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner)
      {
         _storage = storage;
         _tessagesInFlightTracker = tessagesInFlightTracker;
         _taskRunner = taskRunner;
      }

      ///<summary>Starts running the rounds, and the round that a commit or a stream had become due before.</summary>
      internal void Start()
      {
         State.Assert(_loop == null);
         _loop = _taskRunner.RunOnNamedThreadAsync("OutboxNumbering", Loop);
      }

      ///<summary>A unit of work committed rows with no sequence number: a round is due. Once the numbering has stopped, the rows wait<br/>
      /// for the endpoint's next start.</summary>
      internal void NoteACommit()
      {
         Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("commit noted", Compze.Tessaging._private.Diagnostics.WipStepTimings.Start());
         if(_rounds.Locked(it =>
         {
            if(it.HaveStopped) return false;
            DueOneUnder(it);
            return true;
         })) _wake.Set();
      }

      ///<summary>Hands <paramref name="stream"/> what each round numbers for <paramref name="receiverId"/> from now on, and has a round run,<br/>
      /// for what the endpoint's earlier processes left unnumbered.</summary>
      internal void Register(EndpointId receiverId, TessagingConnection.ExactlyOnceDeliveryStream stream)
      {
         _rounds.Locked(it => it.Streams[receiverId] = stream);
         NoteACommit();
      }

      internal void Unregister(EndpointId receiverId, TessagingConnection.ExactlyOnceDeliveryStream stream) =>
         _rounds.Locked(it =>
         {
            if(it.Streams.TryGetValue(receiverId, out var registered) && registered == stream) it.Streams.Remove(receiverId);
         });

      void DueOneUnder(Rounds rounds)
      {
         if(rounds.OneIsDue) return;
         rounds.OneIsDue = true;
         _tessagesInFlightTracker.OutboxNumberingDue();
      }

      void Loop()
      {
         try
         {
            while(true)
            {
               var wipIdle = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
               WaitHandle.WaitAny([_wake, _stopping.Token.WaitHandle]);
               Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, waiting to be woken", wipIdle);
               _stopping.Token.ThrowIfCancellationRequested();
               RunARound();
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
      }

      void RunARound()
      {
         //A round may run with none due: a commit that found one due already, between the wake and this, woke the numbering again.
         var itWasDue = _rounds.Locked(it =>
         {
            var wasDue = it.OneIsDue;
            it.OneIsDue = false;
            return wasDue;
         });
         try
         {
#pragma warning disable VSTHRD002 // On the numbering's own thread (RunOnNamedThreadAsync): the wait holds no thread-pool thread.
            var wipRound = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
            var numbered = _storage.NumberTheCommittedAsync(MostInARound, _stopping.Token).GetAwaiter().GetResult();
            Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, in all", wipRound, numbered.Count);
#pragma warning restore VSTHRD002
            _rounds.Locked(it =>
            {
               foreach(var (receiverId, tessage) in numbered)
                  if(it.Streams.TryGetValue(receiverId, out var stream)) stream.Enqueue(tessage);
               if(numbered.Count == MostInARound)
               {
                  DueOneUnder(it);
                  _wake.Set();
               }
            });
         }
         finally
         {
            if(itWasDue) _tessagesInFlightTracker.OutboxNumberingRan();
         }
      }

      ///<summary>Stops the rounds, once the round running, if any, has ended: what was due waits for the endpoint's next start.</summary>
      internal async Task StopAsync()
      {
         await _stopping.CancelAsync().caf();
         if(_loop != null) await _loop.caf();
         if(_rounds.Locked(it =>
         {
            it.HaveStopped = true;
            var wasDue = it.OneIsDue;
            it.OneIsDue = false;
            return wasDue;
         })) _tessagesInFlightTracker.OutboxNumberingRan();
      }

      public void Dispose()
      {
         _wake.Dispose();
         _stopping.Dispose();
      }
   }
}
