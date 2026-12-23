using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Republishes <see cref="ITessageMarkedFailed"/> for each stored failure on startup. A process can exit<br/>
   /// between recording a failure and notifying observers, so observers must tolerate duplicate notifications.<br/>
   /// With observers registered, the background task waits for publishing capacity. Shutdown waits for it<br/>
   /// to finish before draining administration tevents.</summary>
   sealed class FailureNotificationRepublisher : IDisposable
   {
      const int PageSize = 100;
      const string TaskName = "Republishing the tessages marked failed";

      readonly ITessageStorage _storage;
      readonly ITypeMap _typeMap;
      readonly TessagingSerializer _serializer;
      readonly AdministrationTeventDispatcher _administrationTevents;
      readonly ITaskRunner _taskRunner;
      readonly CancellationTokenSource _stopping = new();
      readonly IAwaitableThreadShared<RepublisherState> _state = IAwaitableThreadShared.New(new RepublisherState());

      internal FailureNotificationRepublisher(ITessageStorage storage, ITypeMap typeMap, TessagingSerializer serializer, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner)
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
         _taskRunner.Run(TaskName, RunAsync);
      }

      ///<summary>Ends the republishing, and waits until it has ended. Does nothing more once it has.</summary>
      internal async Task StopAsync()
      {
         await _stopping.CancelAsync().caf();
         await _state.AwaitAsync(it => !it.IsRunning).caf();
      }

      async Task RunAsync()
      {
         try
         {
            await RepublishAllAsync().caf();
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {} //The endpoint's stop ended it.
         finally
         {
            _state.Update(it => it.IsRunning = false);
         }
      }

      //Read the same order as the administration pages.
      async Task RepublishAllAsync()
      {
         var cursor = FailedTessagesCursor.First;
         while(true)
         {
            var page = await _storage.GetFailedTessagesAsync(FailedTessagesQuery.Page(cursor, PageSize), _stopping.Token).caf();
            foreach(var failed in page)
            {
               _stopping.Token.ThrowIfCancellationRequested();
               await RepublishAsync(failed).caf();
            }

            if(page.Count < PageSize) return;
            cursor = FailedTessagesCursor.After(page[^1]);
         }
      }

      async Task RepublishAsync(ITessagingSqlLayer.FailedTessage failed) =>
         await _administrationTevents.RepublishTessageMarkedFailedAsync(
            new FailingTessage(failed.TessageId, failed.SenderEndpointId, () => failed.Type.Name, TryDeserialize(failed), failed.FailedHandlingAttempts, failed.FailingDuration),
            failed.MarkedFailedUtc,
            new HandlingFailure(failed.ExceptionType, failed.ExceptionMessage, failed.ExceptionStackTrace),
            _stopping.Token).caf();

      ///<summary>Returns the deserialized tessage for a typed notification or null if its type is gone or deserialization fails.</summary>
      ITessage? TryDeserialize(ITessagingSqlLayer.FailedTessage failed)
      {
         if(failed.Type.IsGone)
         {
            this.Log().Warning($"Republishing that tessage {failed.TessageId} was marked failed only untyped: this endpoint's code doesn't have, or doesn't map, the type {failed.Type.GoneTypeName}.");
            return null;
         }

         try
         {
            return failed.DeserializeApplicationTessage(_typeMap, _serializer);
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

      class RepublisherState
      {
         internal bool IsRunning;
      }
   }
}
