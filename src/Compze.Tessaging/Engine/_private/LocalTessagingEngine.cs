using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine._private;

///<summary>The <see cref="ILocalTessagingEngine"/> of a plain container: its stop closes the engine's<br/>
/// <see cref="AdmissionOfUnitsOfWork"/>, waits for the units of work it admitted, then stops the engine's only background work,<br/>
/// the <see cref="TeventObservationDispatcher"/>.</summary>
sealed class LocalTessagingEngine : ILocalTessagingEngine
{
   const string WhatItsStopStops = $"The LocalTessagingEngine of the container ({nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)})";
   static readonly WaitTimeout PatienceWithEachObserverQueue = WaitTimeout.Seconds(30);

   readonly AdmissionOfUnitsOfWork _admission;
   readonly TeventObservationDispatcher _observationDispatcher;

   internal LocalTessagingEngine(AdmissionOfUnitsOfWork admission, TeventObservationDispatcher observationDispatcher)
   {
      _admission = admission;
      _observationDispatcher = observationDispatcher;
   }

   public async Task StopAsync(CancellationToken cancellationToken = default)
   {
      var stopped = false;
      try
      {
         await _admission.CloseAsync(WhatItsStopStops, static _ => {}, cancellationToken).caf();
         await _observationDispatcher.StopAsync(WhatItsStopStops, PatienceWithEachObserverQueue, cancellationToken).caf();
         stopped = true;
      }
      finally
      {
         //A stop that is cancelled, or gives up on an observer queue that won't drain, leaves the engine running.
         if(!stopped) _admission.ReopenAfterAStopThatDidNotComplete();
      }
   }

   public async Task AwaitNoTessagesInFlightAsync(CancellationToken cancellationToken = default) => await _observationDispatcher.DrainAsync(cancellationToken: cancellationToken).caf();
}
