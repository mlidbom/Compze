using Compze.Tessaging.Engine;

namespace Compze.Tessaging.TessageBus;

///<summary>The dynamic observers that one call of <see cref="IDynamicTeventObservers.ObserveTevents(Action{ITeventObservationRegistrar})"/> created. They observe until<br/>
/// they are ended: by <see cref="IDisposable.Dispose"/>, which doesn't wait, or by <see cref="EndAsync"/>, which waits for their<br/>
/// call under way.</summary>
///<remarks>Either end stops queueing tevents for the observers, and drops what is queued for them and not yet begun.<br/>
/// Disposing doesn't wait for a call already under way, so a view disposed on its UI thread can't deadlock with an observer<br/>
/// waiting for that thread: such a call may finish after disposing returns. Disposing is safe from inside the observers' own<br/>
/// calls, and ending them again does nothing more.<br/>
/// An observer whose call publishes, and whose owner must know when that has ended, such as before stopping the engine, is<br/>
/// ended with <see cref="EndAsync"/>: once the engine's stop has begun, it refuses every publication, an observer's too.</remarks>
public interface IDynamicTeventObservation : IDisposable
{
   //review-naming: IDynamicTeventObservation, what IDynamicTeventObservers.ObserveTevents returns, still an IDisposable.

   ///<summary>Ends the observers, as disposing does, then waits, holding no thread, until no call of theirs is under way. So once<br/>
   /// it completes, nothing they do runs any more, such as a publication, and the engine can be stopped.</summary>
   ///<param name="cancellationToken">Ends the wait. The observers have ended all the same, and a call under way goes on.</param>
   ///<returns>A task completed on the thread that runs the end of the observers' last call under way, as that call returns,<br/>
   /// rather than in a continuation queued after it, or completed already when no call is under way. So a caller may block on it.</returns>
   ///<exception cref="InvalidOperationException">Called from inside one of these observers' own calls, which it would wait for.<br/>
   /// <see cref="ILocalTessagingEngine.StopAsync"/> refuses in the same way, called in a unit of work that has published.</exception>
   Task EndAsync(CancellationToken cancellationToken = default);
}
