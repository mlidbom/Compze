using Compze.Contracts;
using Compze.Tessaging.TessageBus;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>The dynamic observers one call to <see cref="TeventObservationDispatcher.ObserveTevents"/> created, which observe until<br/>
   /// this ends them: <see cref="IDynamicTeventObservation"/>.</summary>
   sealed class DynamicObservation : IDynamicTeventObservation
   {
      readonly TeventObservationDispatcher _dispatcher;
      readonly IReadOnlyList<ObserverDispatchQueue> _queues;

      internal DynamicObservation(TeventObservationDispatcher dispatcher, IReadOnlyList<ObserverDispatchQueue> queues)
      {
         _dispatcher = dispatcher;
         _queues = queues;
      }

      public void Dispose() => _dispatcher.EndDynamicObservation(_queues);

      public Task EndAsync(CancellationToken cancellationToken = default)
      {
         //review-naming: EndAsync, the end that waits, beside Dispose, the end that doesn't.
         State.Assert(!_queues.Any(it => it.IsTheCurrentExecutionInsideACallOfItsObserver),
                      () => $"{nameof(IDynamicTeventObservation.EndAsync)} was called from inside a call of one of the observers it ends, so it would wait for itself. Dispose the observation instead, which ends them without waiting.");
         Dispose();
         return TheEndOfTheirLastCallsAsync(cancellationToken);
      }

      ///<summary>Completes as the last of the observers' calls under way returns, on the thread that runs that call's end, or at<br/>
      /// once when none is under way. Cancelling <paramref name="cancellationToken"/> cancels it.</summary>
      Task TheEndOfTheirLastCallsAsync(CancellationToken cancellationToken)
      {
         if(_queues.Count == 0) return Task.CompletedTask;
         var theEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
         var queuesWithACallUnderWay = IThreadShared.New(new HashSet<ObserverDispatchQueue>(_queues));
         var cancellation = cancellationToken.Register(() => theEnd.TrySetCanceled(cancellationToken));
         foreach(var queue in _queues)
            queue.AfterItsLastCall(() =>
            {
               if(!queuesWithACallUnderWay.Locked(it => it.Remove(queue) && it.Count == 0)) return;
               cancellation.Unregister();
               theEnd.TrySetResult();
            });
         return theEnd.Task;
      }
   }
}
