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
   ///<summary>Assigns sequence numbers to committed rows in write order and passes each live delivery stream the tessages<br/>
   /// for its receiver. Committing a batch or starting a stream requests a numbering round.</summary>
   ///<remarks>Units of work write unnumbered rows so concurrent publishers to the same receiver can commit independently.<br/>
   /// A unit of work that commits before another writes its rows precedes it in every stream. Shared tessages have the<br/>
   /// same relative order at all receivers. See <see cref="ITessageStorage.NumberCommittedTessagesAsync"/>.<br/>
   /// Rounds run serially on a dedicated thread. Storage failures are fatal to the endpoint. After a restart, the first<br/>
   /// stream to start requests a round for any remaining rows.</remarks>
   internal sealed class Numbering : IDisposable
   {
      //todo: Two specifications planned with the rounds are missing: that every receiver gets the tessages it shares with
      //   another in the same relative order, and that a numbering reads only after it holds the numbering row's lock, which a
      //   read from an earlier snapshot broke on PostgreSQL in a prototype.
      ///<summary>Maximum rows per round. A full batch schedules another round immediately.<br/>
      /// Well below SQL Server's lock escalation threshold of 5,000 locks on a table, so a round doesn't take the table.</summary>
      const int MaxRowsPerRound = 500;

      readonly ITessageStorage _storage;
      readonly ITessagesInFlightTracker _tessagesInFlightTracker;
      readonly ITaskRunner _taskRunner;
      readonly IThreadShared<Rounds> _rounds = IThreadShared.New(new Rounds());
      readonly AutoResetEvent _wake = new(false);
      readonly CancellationTokenSource _stopping = new();
      Task? _loop;

      sealed class Rounds
      {
         ///<summary>A pending round counts as work in flight from the first request until completion.</summary>
         internal bool IsRoundPending;
         internal bool IsStopped;
         internal readonly Dictionary<EndpointId, TessagingConnection.ExactlyOnceDeliveryStream> Streams = [];
      }

      internal Numbering(ITessageStorage storage, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner)
      {
         _storage = storage;
         _tessagesInFlightTracker = tessagesInFlightTracker;
         _taskRunner = taskRunner;
      }

      ///<summary>Starts the numbering thread, including any round requested before startup.</summary>
      internal void Start()
      {
         State.Assert(_loop == null);
         _loop = _taskRunner.RunOnNamedThreadAsync("OutboxNumbering", Loop);
      }

      ///<summary>Requests numbering for newly committed rows. After shutdown the rows await the next startup.</summary>
      internal void OnCommitted() => RequestRound();

      ///<summary>Registers <paramref name="stream"/> for subsequent batches for <paramref name="receiverId"/> and requests<br/>
      /// numbering for any unnumbered rows from previous processes.</summary>
      internal void Register(EndpointId receiverId, TessagingConnection.ExactlyOnceDeliveryStream stream)
      {
         _rounds.Locked(it => it.Streams[receiverId] = stream);
         RequestRound();
      }

      internal void Unregister(EndpointId receiverId, TessagingConnection.ExactlyOnceDeliveryStream stream) =>
         _rounds.Locked(it =>
         {
            if(it.Streams.TryGetValue(receiverId, out var registered) && registered == stream) it.Streams.Remove(receiverId);
         });

      void RequestRound()
      {
         if(_rounds.Locked(it =>
         {
            if(it.IsStopped) return false;
            MarkRoundPending(it);
            return true;
         })) _wake.Set();
      }

      void MarkRoundPending(Rounds rounds)
      {
         if(rounds.IsRoundPending) return;
         rounds.IsRoundPending = true;
         _tessagesInFlightTracker.OutboxNumberingDue();
      }

      void Loop()
      {
         try
         {
            while(true)
            {
               WaitHandle.WaitAny([_wake, _stopping.Token.WaitHandle]);
               _stopping.Token.ThrowIfCancellationRequested();
               RunRound();
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
      }

      void RunRound()
      {
         //A second wake signal can arrive before the first round clears the pending flag.
         var wasRoundPending = _rounds.Locked(it =>
         {
            var wasDue = it.IsRoundPending;
            it.IsRoundPending = false;
            return wasDue;
         });
         try
         {
            //Shutdown waits for this round. Some engines report cancellation as a server error, which would be fatal.
#pragma warning disable VSTHRD002 // Waiting on the dedicated numbering thread blocks no thread-pool thread.
            var numbered = _storage.NumberCommittedTessagesAsync(MaxRowsPerRound, CancellationToken.None).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
            _rounds.Locked(it =>
            {
               foreach(var receiverTessages in numbered.GroupBy(numberedTessage => numberedTessage.ReceiverId))
                  if(it.Streams.TryGetValue(receiverTessages.Key, out var stream)) stream.Enqueue([..receiverTessages.Select(numberedTessage => numberedTessage.Tessage)]);
               if(numbered.Count == MaxRowsPerRound)
               {
                  MarkRoundPending(it);
                  _wake.Set();
               }
            });
         }
         finally
         {
            if(wasRoundPending) _tessagesInFlightTracker.OutboxNumberingRan();
         }
      }

      ///<summary>Waits for the current round to finish. Pending work resumes on the next startup.</summary>
      internal async Task StopAsync()
      {
         await _stopping.CancelAsync().caf();
         if(_loop != null) await _loop.caf();
         if(_rounds.Locked(it =>
         {
            it.IsStopped = true;
            var wasDue = it.IsRoundPending;
            it.IsRoundPending = false;
            return wasDue;
         })) _tessagesInFlightTracker.OutboxNumberingRan();
      }

      public void Dispose()
      {
         State.Assert(_loop is null or { IsCompleted: true });
         _wake.Dispose();
         _stopping.Dispose();
      }
   }
}
