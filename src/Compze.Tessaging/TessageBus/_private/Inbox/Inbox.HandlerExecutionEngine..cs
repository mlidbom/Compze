using System.Transactions;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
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
      TessageHandlerRoster roster,
      OrderingPartitioner orderingPartitioner,
      IScopeFactory scopeFactory,
      ITessageStorage storage,
      ITaskRunner taskRunner,
      RetryPolicy retryPolicy,
      AdministrationTeventDispatcher administrationTevents,
      EndpointId endpointId, InboxClock clock) : IDisposable, IAsyncDisposable
   {
      Task? _awaitDispatchableTessageLoop;
      bool _disposed;

      readonly Coordinator _coordinator = new(globalStateTracker, taskRunner, storage, scopeFactory, executor, roster, orderingPartitioner, retryPolicy, administrationTevents, endpointId, clock);
      readonly ITaskRunner _taskRunner = taskRunner;

      ///<summary>Enqueues a tessage <paramref name="sender"/> sent, for handling, behind every tessage enqueued before it.<br/>
      /// <paramref name="failuresSoFar"/> is how its handling has already failed: <see cref="HandlingFailuresSoFar.None"/> for a<br/>
      /// tessage just received, what the endpoint's previous process recorded for one the recovery scan enqueues again.</summary>
      internal void Enqueue(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar)
      {
         this.Log().Debug($"Enqueueing {transportTessage.TessageTypeEnum} tessage {transportTessage.TessageId}");
         _coordinator.EnqueueTessageTask(transportTessage, sender, failuresSoFar);
      }

      ///<summary>Runs <paramref name="retry"/> in its turn among the changes of failed marks, unless the line holds the tessage<br/>
      /// <paramref name="tessageId"/> — see <see cref="Coordinator.RetryInTurnAsync"/>.</summary>
      internal Task RetryInTurnAsync(TessageId tessageId, Func<CancellationToken, Task> retry, CancellationToken cancellationToken) => _coordinator.RetryInTurnAsync(tessageId, retry, cancellationToken);

      ///<summary>Enqueues a retried tessage, its failing time zero — see <see cref="Coordinator.EnqueueRetriedTessageTask"/>.</summary>
      internal void EnqueueRetried(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar) => _coordinator.EnqueueRetriedTessageTask(transportTessage, sender, failuresSoFar);

      ///<summary>Opens the admission of the tessages the endpoint sends itself — see<br/>
      /// <see cref="Coordinator.StartAdmittingTessagesSentToItself"/>.</summary>
      internal void StartAdmittingTessagesSentToItself() => _coordinator.StartAdmittingTessagesSentToItself();

      ///<summary>Starts dispatching what the line holds — see <see cref="Coordinator.StartHandling"/>.</summary>
      internal void StartHandling() => _coordinator.StartHandling();

      ///<summary>From now on, tries none of <paramref name="partition"/>'s tessages — see <see cref="Coordinator.TakeOffline"/>.</summary>
      internal void TakeOffline(OrderingPartitionId partition) => _coordinator.TakeOffline(partition);

      ///<summary>Handles <paramref name="partition"/>'s tessages again — see <see cref="Coordinator.BringOnline"/>.</summary>
      internal void BringOnline(OrderingPartitionId partition) => _coordinator.BringOnline(partition);

      ///<summary>Begins admitting a tessage the endpoint sends itself — see <see cref="Coordinator.BeginAdmittingATessageSentToItself"/>.</summary>
      internal Coordinator.AdmissionOfATessageSentToItself BeginAdmittingATessageSentToItself(string whatItAdmits, Transaction sendersTransaction) =>
         _coordinator.BeginAdmittingATessageSentToItself(whatItAdmits, sendersTransaction);

      ///<summary>Refuses the tessages the endpoint sends itself from now on, and waits for those being admitted — see<br/>
      /// <see cref="Coordinator.StopAdmittingTessagesSentToItselfAsync"/>.</summary>
      internal Task StopAdmittingTessagesSentToItselfAsync(Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor) => _coordinator.StopAdmittingTessagesSentToItselfAsync(reportTheUnitsOfWorkItWaitsFor);

      ///<summary>Drains the inbox for shutdown and stops handling — see <see cref="Coordinator.DrainAndStopAsync"/>.</summary>
      internal Task DrainAndStopHandlingAsync(CancellationToken cancellationToken) => _coordinator.DrainAndStopAsync(cancellationToken);

      ///<summary>Stops handling the moment <paramref name="cancellationToken"/> is cancelled — see<br/>
      /// <see cref="Coordinator.StopHandlingWhenCancelled"/>.</summary>
      internal CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken cancellationToken) => _coordinator.StopHandlingWhenCancelled(cancellationToken);

      void AwaitDispatchableTessageThreadLoop()
      {
         try
         {
            while(true)
            {
               var task = _coordinator.AwaitExecutableHandlerExecutionTask();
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
         _awaitDispatchableTessageLoop = _taskRunner.RunOnNamedThreadAsync(
            nameof(AwaitDispatchableTessageThreadLoop),
            AwaitDispatchableTessageThreadLoop,
            ThreadPriority.AboveNormal);
      }

      ///<summary>Stops handling and awaits the dispatch loop thread's end, holding no thread while it does; throws a<br/>
      /// <see cref="TimeoutException"/> if the thread takes longer than 5 seconds to end. The inbox and the container both<br/>
      /// dispose the engine: only the first disposal does anything.</summary>
      public async ValueTask DisposeAsync()
      {
         if(_disposed) return;
         _disposed = true;

         await _coordinator.StopAsync().caf();
         //The endpoint's stop refused them already, unless it failed before it could.
         await _coordinator.StopAdmittingTessagesSentToItselfAsync(static _ => {}).caf();
         if(_awaitDispatchableTessageLoop != null)
         {
            this.Log().Info("Stopping");
            await _awaitDispatchableTessageLoop.WaitAsync(5.Seconds()).caf();
            _awaitDispatchableTessageLoop = null;
            this.Log().Info("Stopped");
         }
         _coordinator.Dispose();
      }

      ///<summary>The backstop for a container disposed synchronously: the inbox's own disposal has stopped the loop already, so<br/>
      /// this waits only in a composition that disposes the engine without the inbox.</summary>
      public void Dispose()
      {
         //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
         //   holds this thread, and stalls while the thread pool is busy. See
         //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
         DisposeAsync().AsTask().WaitUnwrappingException();
      }
   }
}
