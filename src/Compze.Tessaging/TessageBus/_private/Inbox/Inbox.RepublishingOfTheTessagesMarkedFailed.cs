using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Publishes again, after each start of the endpoint, that each tessage its inbox holds marked failed was marked<br/>
   /// failed (<see cref="ITessageMarkedFailed"/>), as the record holds it.</summary>
   ///<remarks>The endpoint's process may end between a mark's commit and the end of its observers' calls, and a flow waiting<br/>
   /// to hear of the mark would then wait for ever. The mark is the record, and the start reads it, so no row, column or<br/>
   /// outbox is added: observers hear of each mark at least once, and must be safe to hear of it again.</remarks>
   ///<remarks>Runs on a task of its own, off the start's path, and waits for room in the publishing queue rather than drop a<br/>
   /// mark. Does nothing when nothing observes the endpoint's administration tevents. The endpoint's stop ends it, and waits<br/>
   /// for it to end, before the administration tevents' dispatch drains.</remarks>
   sealed class RepublishingOfTheTessagesMarkedFailed : IDisposable
   {
      const int PageSize = 100;
      const string TaskName = "Republishing the tessages marked failed";

      readonly ITessageStorage _storage;
      readonly ITypeMap _typeMap;
      readonly ITessagingSerializer _serializer;
      readonly AdministrationTeventDispatcher _administrationTevents;
      readonly ITaskRunner _taskRunner;
      readonly CancellationTokenSource _stopping = new();
      readonly IAwaitableThreadShared<NonThreadsafeState> _state = IAwaitableThreadShared.New(new NonThreadsafeState());

      internal RepublishingOfTheTessagesMarkedFailed(ITessageStorage storage, ITypeMap typeMap, ITessagingSerializer serializer, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner)
      {
         _storage = storage;
         _typeMap = typeMap;
         _serializer = serializer;
         _administrationTevents = administrationTevents;
         _taskRunner = taskRunner;
      }

      ///<summary>Starts republishing, on a task of its own, unless nothing observes the endpoint's administration tevents.</summary>
      internal void Start()
      {
         if(!_administrationTevents.HasObservers) return;
         _state.Update(it => it.IsRunning = true);
         _taskRunner.Run(TaskName, RepublishThenEndAsync);
      }

      ///<summary>Ends the republishing, and waits until it has ended. Does nothing more once it has.</summary>
      internal async Task StopAsync()
      {
         await _stopping.CancelAsync().caf();
         await _state.AwaitAsync(it => !it.IsRunning).caf();
      }

      async Task RepublishThenEndAsync()
      {
         try
         {
            await RepublishEachAsync().caf();
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {} //The endpoint's stop ended it.
         finally
         {
            _state.Update(it => it.IsRunning = false);
         }
      }

      //Keyset paging by the rows' place in the inbox table, as the administration API's pages.
      async Task RepublishEachAsync()
      {
         var afterGeneratedId = 0L;
         while(true)
         {
            var page = await _storage.GetFailedTessagesAsync(afterGeneratedId, PageSize).caf();
            foreach(var failed in page)
            {
               _stopping.Token.ThrowIfCancellationRequested();
               await RepublishAsync(failed).caf();
            }

            if(page.Count < PageSize) return;
            afterGeneratedId = page[^1].GeneratedId;
         }
      }

      async Task RepublishAsync(ITessagingSqlLayer.FailedTessage failed) =>
         await _administrationTevents.RepublishTessageMarkedFailedAsync(
            new FailingTessage(failed.TessageId, failed.SenderEndpointId, failed.TypeId.Type, DeserializedOrNull(failed), failed.FailedTries, failed.FailingTime),
            failed.MarkedFailedUtc,
            new HandlingFailure(failed.ExceptionType, failed.ExceptionMessage, failed.ExceptionStackTrace),
            _stopping.Token).caf();

      ///<summary>The tessage, deserialized, for the form of the tevent typed by it; null when its body can't be deserialized, which<br/>
      /// is often why its tries failed.</summary>
      ITessage? DeserializedOrNull(ITessagingSqlLayer.FailedTessage failed)
      {
         try
         {
            return new TransportTessage.InComing(failed.SerializedTessage, failed.TypeId.CanonicalString, failed.TessageId, _typeMap, _serializer).DeserializeTessageAndCacheForNextCall();
         }
#pragma warning disable CA1031 //One tessage of the walk: whatever its deserialization fails with, it is republished untyped, the failure logged, and the walk goes on.
         catch(Exception deserializationFailure)
#pragma warning restore CA1031
         {
            this.Log().Warning(deserializationFailure, $"Republishing that tessage {failed.TessageId} was marked failed only untyped: its body could not be deserialized.");
            return null;
         }
      }

      public void Dispose() => _stopping.Dispose();

      class NonThreadsafeState
      {
         internal bool IsRunning;
      }
   }
}
