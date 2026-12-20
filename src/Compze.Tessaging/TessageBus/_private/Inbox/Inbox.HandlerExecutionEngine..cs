using System.Transactions;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   // ReSharper disable once ArrangeTypeMemberModifiers Resharper is confused. If I remove Internal my code stops compiling.
   internal partial class HandlerExecutionEngine(
      ITessagesInFlightTracker globalStateTracker,
      TessageHandlerExecutor executor,
      TessageHandlerRoster handlerMap,
      OrderingPartitioner orderingPartitioner,
      IScopeFactory scopeFactory,
      ITessageStorage storage,
      ITaskRunner taskRunner,
      RetryPolicy retryPolicy,
      AdministrationTeventDispatcher administrationTevents,
      EndpointId endpointId, InboxClock clock) : IAsyncDisposable
   {
      Task? _dispatchLoop;
      bool _disposed;

      readonly Coordinator _coordinator = new(globalStateTracker, taskRunner, storage, scopeFactory, executor, handlerMap, orderingPartitioner, retryPolicy, administrationTevents, endpointId, clock);
      readonly ITaskRunner _taskRunner = taskRunner;

      ///<summary>Enqueues a tessage <paramref name="sender"/> sent, for handling, behind every tessage enqueued before it.<br/>
      /// <paramref name="failureHistory"/> is how its handling has already failed: <see cref="HandlingFailureHistory.None"/> for a<br/>
      /// tessage just received, what the endpoint's previous process recorded for one the recovery scan enqueues again.</summary>
      internal void Enqueue(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailureHistory failureHistory)
      {
         this.Log().Debug($"Enqueueing {transportTessage.TessageTypeEnum} tessage {transportTessage.TessageId}");
         _coordinator.EnqueueTessageTask(transportTessage, sender, failureHistory);
      }

      ///<summary>Serializes <paramref name="retry"/> with failure status changes unless the inbox already holds the tessage.</summary>
      internal Task RetryExclusivelyAsync(TessageId tessageId, Func<CancellationToken, Task> retry, CancellationToken cancellationToken) => _coordinator.RetryExclusivelyAsync(tessageId, retry, cancellationToken);

      ///<summary>Enqueues a retried tessage, with zero failing duration — see <see cref="Coordinator.EnqueueRetriedTessageTask"/>.</summary>
      internal void EnqueueRetried(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailureHistory failureHistory) => _coordinator.EnqueueRetriedTessageTask(transportTessage, sender, failureHistory);

      ///<summary>Opens the admission of the tessages the endpoint sends itself — see<br/>
      /// <see cref="Coordinator.OpenSelfSendAdmission"/>.</summary>
      internal void OpenSelfSendAdmission() => _coordinator.OpenSelfSendAdmission();

      ///<summary>Starts dispatching from the ready queue — see <see cref="Coordinator.StartHandling"/>.</summary>
      internal void StartHandling() => _coordinator.StartHandling();

      ///<summary>Suspends handling of <paramref name="partition"/>'s tessages — see <see cref="Coordinator.TakeOffline"/>.</summary>
      internal void TakeOffline(OrderingPartitionId partition) => _coordinator.TakeOffline(partition);

      ///<summary>Handles <paramref name="partition"/>'s tessages again — see <see cref="Coordinator.BringOnline"/>.</summary>
      internal void BringOnline(OrderingPartitionId partition) => _coordinator.BringOnline(partition);

      ///<summary>Begins admitting a tessage the endpoint sends itself — see <see cref="Coordinator.StartSelfSendAdmission"/>.</summary>
      internal Coordinator.SelfSendAdmission StartSelfSendAdmission(string tessageDescription, Transaction senderTransaction) =>
         _coordinator.StartSelfSendAdmission(tessageDescription, senderTransaction);

      ///<summary>Rejects the tessages the endpoint sends itself from now on, and waits for those being admitted — see<br/>
      /// <see cref="Coordinator.CloseSelfSendAdmissionAsync"/>.</summary>
      internal Task CloseSelfSendAdmissionAsync(Action<IReadOnlyList<string>> reportPendingUnitsOfWork) => _coordinator.CloseSelfSendAdmissionAsync(reportPendingUnitsOfWork);

      ///<summary>Drains the inbox for shutdown and stops handling — see <see cref="Coordinator.DrainAndStopAsync"/>.</summary>
      internal Task DrainAndStopHandlingAsync(CancellationToken cancellationToken) => _coordinator.DrainAndStopAsync(cancellationToken);

      ///<summary>Stops handling the moment <paramref name="cancellationToken"/> is cancelled — see<br/>
      /// <see cref="Coordinator.StopHandlingWhenCancelled"/>.</summary>
      internal CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken cancellationToken) => _coordinator.StopHandlingWhenCancelled(cancellationToken);

      void RunDispatchLoop()
      {
         try
         {
            while(true)
            {
               var task = _coordinator.AwaitNextDispatch();
               task.Execute();
            }
         }
         catch(OperationCanceledException) when(_coordinator.IsStopping) {}
         catch(ObjectDisposedException) when(_coordinator.IsStopping) {}
      }

      internal Task OpenTommandRunnerAsync(CancellationToken stopping) => _coordinator.OpenTommandRunnerAsync(stopping);
      internal Task CloseTommandRunnerAfterJoiningAsync() => _coordinator.CloseTommandRunnerAfterJoiningAsync();

      internal void Start()
      {
         this.Log().Info("Starting");
         _coordinator.StartClock();
         _dispatchLoop = _taskRunner.RunOnNamedThreadAsync(
            nameof(RunDispatchLoop),
            RunDispatchLoop,
            ThreadPriority.AboveNormal);
      }

      ///<summary>Stops handling and awaits dispatch loop termination without blocking a thread. Throws<br/>
      /// <see cref="TimeoutException"/> if the thread takes longer than five seconds. Only the first disposal takes effect.</summary>
      public async ValueTask DisposeAsync()
      {
         if(_disposed) return;
         _disposed = true;

         await _coordinator.StopAsync().caf();
         //The endpoint's stop already rejected new admissions, unless it failed before it could.
         await _coordinator.CloseSelfSendAdmissionAsync(static _ => {}).caf();
         if(_dispatchLoop != null)
         {
            this.Log().Info("Stopping");
            await _dispatchLoop.WaitAsync(5.Seconds()).caf();
            _dispatchLoop = null;
            this.Log().Info("Stopped");
         }
         _coordinator.Dispose();
      }
   }
}
