using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine._private;

///<summary>The <see cref="ILocalTessagingEngine"/> of a plain container: its stop closes the engine's<br/>
/// <see cref="AdmissionOfUnitsOfWork"/>, waits for the units of work it admitted, then stops the engine's only background work,<br/>
/// the <see cref="TeventObservationDispatcher"/>.</summary>
sealed class LocalTessagingEngine : ILocalTessagingEngine
{
   const string WhatItsStopStops = $"The LocalTessagingEngine of the container ({nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)})";

   readonly AdmissionOfUnitsOfWork _admission;
   readonly TeventObservationDispatcher _observationDispatcher;

   internal LocalTessagingEngine(AdmissionOfUnitsOfWork admission, TeventObservationDispatcher observationDispatcher)
   {
      _admission = admission;
      _observationDispatcher = observationDispatcher;
   }

   public async Task StopAsync(CancellationToken cancellationToken = default)
   {
      State.Assert(!_admission.HasAdmitted(UnitOfWorkId.OfTheAmbientTransaction()),
                   () => $"{nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)} was called in a unit of work that has published through the engine, so it could never complete: it waits for every such unit of work to commit or roll back before it drains the observers, and this one can't end until the stop has. Stop the engine once the unit of work has ended.");
      var stopped = false;
      try
      {
         await _admission.CloseAsync(WhatItsStopStops, static _ => {}, cancellationToken).caf();
         await _observationDispatcher.StopAsync(WhatItsStopStops, TeventObservationDispatcher.PatienceWithEachObserverQueue, cancellationToken).caf();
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
