using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Threading;

namespace Compze.Tessaging.Administration._private.Tevents;

sealed partial class AdministrationTeventDispatcher
{
   ///<summary>One observer's bounded queue: the tevents it observes, handed to it one at a time, in order, each in a fresh scope<br/>
   /// with no transaction. When the queue drops a tevent, the observer, if it observes<br/>
   /// <see cref="IAdministrationTeventsMayHaveBeenMissed"/>, is told so before its next tevent.</summary>
   sealed class ObserverQueue
   {
      readonly AdministrationTeventObserver _observer;
      readonly EndpointId _endpointId;
      readonly IScopeFactory _scopeFactory;
      readonly DroppingDispatchQueue<IAdministrationTevent> _queue;

      internal ObserverQueue(AdministrationTeventObserver observer, EndpointId endpointId, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITaskRunner taskRunner, int capacity)
      {
         _observer = observer;
         _endpointId = endpointId;
         _scopeFactory = scopeFactory;
         _queue = new DroppingDispatchQueue<IAdministrationTevent>("Administration tevent observation", capacity, (tevent, _) => ObserveAsync(tevent), TellThatTeventsMayHaveBeenMissedAsync, backgroundExceptionReporter, taskRunner);
      }

      internal bool Observes(IAdministrationTevent tevent) => _observer.Observes(tevent);

      ///<summary>Queues <paramref name="tevent"/> for the observer: false when its queue was full, and the tevent dropped.</summary>
      internal bool TryEnqueue(IAdministrationTevent tevent, DateTime readFromUtc) => _queue.TryEnqueue(tevent, readFromUtc);

      internal Task AwaitDrainedAsync(WaitTimeout timeout) => _queue.AwaitDrainedAsync(timeout);

      async Task ObserveAsync(IAdministrationTevent tevent) =>
         await _scopeFactory.ExecuteInIsolatedScopeAsync(scope => _observer.ObserveAsync(tevent, scope)).caf();

      async Task TellThatTeventsMayHaveBeenMissedAsync(DateTime readFromUtc)
      {
         var mayHaveBeenMissed = new AdministrationTeventsMayHaveBeenMissed(_endpointId, readFromUtc);
         if(Observes(mayHaveBeenMissed)) await ObserveAsync(mayHaveBeenMissed).caf();
      }
   }
}
