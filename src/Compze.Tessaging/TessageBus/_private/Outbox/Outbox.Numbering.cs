using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.Outbox;

partial class Outbox
{
   ///<summary>The outbox's numbering: gives the rows that units of work committed with no sequence number theirs in their receivers'<br/>
   /// delivery streams, round by round, in the order the rows were written, and hands each live stream its newly numbered tessages.<br/>
   /// A unit of work's commit wakes it, as does a stream that starts.</summary>
   //wip: the counter-lock study's prototype, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md on its
   //   branch. Not for main.
   internal sealed class Numbering : IDisposable
   {
      ///<summary>The most dispatching rows one round numbers.</summary>
      internal const int MostInARound = 500;

      readonly ITessageStorage _storage;
      readonly ITessagesInFlightTracker _tessagesInFlightTracker;
      readonly IThreadShared<Rounds> _rounds = IThreadShared.New(new Rounds());
      readonly AutoResetEvent _wake = new(false);
      readonly CancellationTokenSource _stopping = new();
      Thread? _thread;

      sealed class Rounds
      {
         ///<summary>Whether something was committed or started since the last round began: one more round is due. While it is, the<br/>
         /// tessages-in-flight tracker counts one backlog being loaded, so the testing host is not at rest.</summary>
         internal bool OneIsDue;
         internal bool HaveStopped;
         internal readonly Dictionary<EndpointId, TessagingConnection.ExactlyOnceDeliveryStream> Streams = [];
      }

      internal Numbering(ITessageStorage storage, ITessagesInFlightTracker tessagesInFlightTracker)
      {
         _storage = storage;
         _tessagesInFlightTracker = tessagesInFlightTracker;
      }

      ///<summary>A unit of work committed rows with no sequence number: a round is due. Once the numbering has stopped, the rows wait for<br/>
      /// the endpoint's next start.</summary>
      internal void NoteACommit()
      {
         if(!_rounds.Locked(it =>
         {
            if(it.HaveStopped) return false;
            DueOneUnder(it);
            return true;
         })) return;
         StartTheThreadOnce();
         _wake.Set();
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
         _tessagesInFlightTracker.BeganLoadingExactlyOnceBacklog();
      }

      void StartTheThreadOnce() => _rounds.Locked(it =>
      {
         if(_thread != null || it.HaveStopped) return;
         _thread = new Thread(Loop) {IsBackground = true, Name = "OutboxNumbering"};
         _thread.Start();
      });

      void Loop()
      {
         while(!_stopping.IsCancellationRequested)
         {
            WaitHandle.WaitAny([_wake, _stopping.Token.WaitHandle]);
            if(_stopping.IsCancellationRequested) break;
            RunARound();
         }
         //What a round was due for waits for the endpoint's next start.
         if(_rounds.Locked(it =>
         {
            it.HaveStopped = true;
            var wasDue = it.OneIsDue;
            it.OneIsDue = false;
            return wasDue;
         })) _tessagesInFlightTracker.FinishedLoadingExactlyOnceBacklog();
      }

      void RunARound()
      {
         var itWasDue = _rounds.Locked(it =>
         {
            var wasDue = it.OneIsDue;
            it.OneIsDue = false;
            return wasDue;
         });
         try
         {
#pragma warning disable VSTHRD002 // On the numbering's own thread.
            var numbered = _storage.NumberTheCommittedAsync(MostInARound, _stopping.Token).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
            _rounds.Locked(it =>
            {
               HandOverUnder(it, numbered);
               if(numbered.Count == MostInARound)
               {
                  DueOneUnder(it);
                  _wake.Set();
               }
            });
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
         //wip: a prototype's handling: a numbering that fails is tried again a second later. Built for main, a failure of the endpoint's
         //   own storage would be fatal, as it is to a delivery stream.
         catch(Exception exception)
         {
            this.Log().Error(exception, "The outbox's numbering failed. It is tried again in a second.");
            _rounds.Locked(DueOneUnder);
            if(!_stopping.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(1))) _wake.Set();
         }
         finally
         {
            if(itWasDue) _tessagesInFlightTracker.FinishedLoadingExactlyOnceBacklog();
         }
      }

      ///<summary>Hands each live stream what a unit of work numbered for its receiver, once that unit of work has committed.</summary>
      internal void HandOver(IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)> numbered) => _rounds.Locked(it => HandOverUnder(it, numbered));

      static void HandOverUnder(Rounds rounds, IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)> numbered)
      {
         foreach(var (receiverId, tessage) in numbered)
            if(rounds.Streams.TryGetValue(receiverId, out var stream))
               stream.Enqueue(new TransportTessage.OutGoing(tessage.TypeId,
                                                            tessage.SerializedTessage,
                                                            //Nothing on the exactly-once path reads the deserialized tessage: the wire carries the body.
                                                            null!,
                                                            tessage.TessageId,
                                                            tessage.DeliveryStreamSequenceNumber));
      }

      internal void Stop()
      {
         _stopping.Cancel();
         var thread = _rounds.Locked(it =>
         {
            //A numbering whose thread never started has nothing to wait for.
            if(_thread == null)
            {
               it.HaveStopped = true;
               if(it.OneIsDue) _tessagesInFlightTracker.FinishedLoadingExactlyOnceBacklog();
               it.OneIsDue = false;
            }
            return _thread;
         });
         thread?.Join();
      }

      bool _disposed;

      public void Dispose()
      {
         if(_disposed) return;
         _disposed = true;
         Stop();
         _wake.Dispose();
         _stopping.Dispose();
      }
   }
}
