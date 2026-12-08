using Compze.Tessaging.Engine.Wiring;

namespace Compze.Tessaging.Engine;

///<summary>The LocalTessagingEngine of a plain container, composed by <see cref="LocalTessagingEngineRegistrar.LocalTessagingEngine"/>:<br/>
/// the object its lifecycle is driven through. Resolve it from the container to stop the engine before disposing the container,<br/>
/// or to wait for its observers.</summary>
///<remarks>The engine's one piece of background work is dispatching committed tevents to their observers, off the publishing<br/>
/// thread. Unless the engine is stopped first, the container's disposal finishes that work: as its first step, while the container<br/>
/// still begins the scopes the observers run in, disposal does a stop's job and waits for the observers. Disposed synchronously,<br/>
/// it holds the disposing thread meanwhile; disposed asynchronously, it may go on disposing the rest of the container on whichever<br/>
/// thread the last observer finished on. <see cref="StopAsync"/> does that job before disposal, so disposal only releases.<br/>
/// An endpoint composition has no <see cref="ILocalTessagingEngine"/>: an endpoint's own stop stops its engine.</remarks>
///<remarks>A generic host given the container through <c>MicrosoftServiceProviderFactory</c> or <c>CompzeAutofacServiceProviderFactory</c><br/>
/// disposes the container the same way when it is disposed. Only the service provider of the container that underlies Compze's,<br/>
/// disposed directly, bypasses the container's disposal and so its stop: what the observers had yet to observe is then dropped, and<br/>
/// the disposal throws an <see cref="InvalidOperationException"/> that says how many observations were dropped.</remarks>
public interface ILocalTessagingEngine
{
   ///<summary>Stops the engine: refuses every unit of work that would begin publishing a tevent from now on, waits for those that<br/>
   /// began before to commit or roll back, then waits, holding no thread, until every tevent committed has been observed by every<br/>
   /// observer that observes it. A refused unit of work gets an <see cref="InvalidOperationException"/> at the publish, so it rolls<br/>
   /// back, and so does a unit of work that would begin publishing once the engine has stopped, since no observer would observe what<br/>
   /// it publishes. Disposes nothing: dispose the container afterwards as usual. Stopping a stopped engine does nothing more.</summary>
   ///<remarks>An observer that publishes while the stop waits for the observers is refused too: its failure is reported as any<br/>
   /// observer's is.</remarks>
   ///<param name="cancellationToken">Ends the wait before the units of work and the observers have caught up. The engine then has<br/>
   /// not stopped: it goes on publishing, its observers go on observing, and a later stop, or the container's disposal, waits for them.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before every unit of work and observer had caught up.</exception>
   ///<exception cref="InvalidOperationException">It was called in a unit of work that has published through the engine, which it would<br/>
   /// wait for, and which can't end before the stop does. It throws at once, and the engine goes on running.</exception>
   Task StopAsync(CancellationToken cancellationToken = default);

   ///<summary>Waits, holding no thread, until no tessage is in flight in the engine. Leaves the engine running: such as for<br/>
   /// a specification that asserts on what an observer did, and goes on, or for a batch step or a tool of an application that waits<br/>
   /// until the observers have caught up before it reports, exports or backs up.</summary>
   ///<remarks>The tessages in flight in this engine are the committed tevents its observers have yet to observe, so it waits until every<br/>
   /// tevent committed so far has been observed by every observer that observes it, including what the observers themselves publish<br/>
   /// meanwhile.<br/>
   /// <b>No tessage is in flight only while nothing else publishes.</b> A tevent committed during the wait, by code other than the<br/>
   /// observers, may or may not be waited for, and one committed after it returns is in flight again. So it is for code that controls<br/>
   /// what runs, such as a specification or a batch step that has finished its own changes.<br/>
   /// It waits at most 30 seconds for each observer's queue, and throws <see cref="Compze.Threading.Exceptions.AwaitingConditionTimeoutException"/><br/>
   /// when one hasn't emptied by then, such as behind an observer that hangs.</remarks>
   ///<param name="cancellationToken">Ends the wait. The observers go on observing what was published, and a later wait waits for them.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before no tessage was in flight.</exception>
   Task AwaitNoTessagesInFlightAsync(CancellationToken cancellationToken = default);
}
