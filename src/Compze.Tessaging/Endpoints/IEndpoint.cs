using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.Exceptions;

namespace Compze.Tessaging.Endpoints;

///<summary>
/// One deployable unit of a Compze application: its own dependency injection container and the machinery that listens and
/// sends on its behalf. An endpoint is a plain composition root — what it is, is decided entirely by its
/// <see cref="EndpointDeclaration{TIdentity}"/> and the <see cref="IEndpointEnvironment"/> it is built in — and it is
/// first-class: construct it, <see cref="StartAsync"/> it, dispose it. It drives its own lifecycle phases in order —
/// listen → announce → send on the way up, retract → stop sending → stop listening on the way down (<see cref="StopAsync"/>,
/// which disposal runs unless the endpoint already stopped) — so an announced address is always one that is actually
/// listening. An <see cref="IEndpointHost"/> is an optional convenience owning several endpoints' lifecycles in one process;
/// it adds nothing an endpoint cannot do alone.
///</summary>
public interface IEndpoint : IAsyncDisposable
{
   ///<summary>Resolves services from the endpoint's container — the way application code outside a message handler reaches the endpoint's services.</summary>
   IRootResolver ServiceLocator { get; }

   ///<summary>True when both the listening and the sending phase have started.</summary>
   bool IsRunning { get; }

   ///<summary>Starts the endpoint, driving its lifecycle phases in order: listen (the endpoint's machinery initializes and<br/>
   /// its one transport server starts), announce (the listening address is announced to every declared announcer), send (the<br/>
   /// endpoint's router converges on its registry's membership and delivery starts). Completes when the endpoint has started;<br/>
   /// whether the endpoints it converses with have been <em>discovered</em> is topology convergence, continuing at signal<br/>
   /// latency after the start — an application that wants that wait paid up front awaits <see cref="AwaitReadinessAsync"/><br/>
   /// before opening traffic.</summary>
   ///<exception cref="ObjectDisposedException"><see cref="IAsyncDisposable.DisposeAsync"/> has been called on this endpoint.</exception>
   Task StartAsync();

   ///<summary>Completes when the endpoint has stopped: through <see cref="StopAsync"/>, through disposal, or on its own, on a<br/>
   /// fatal failure. Faults when a fatal failure stopped it, or stopping it failed, with what <see cref="StopAsync"/> and<br/>
   /// disposal throw. Await it to learn when the endpoint stops on its own.</summary>
   ///<remarks>A fatal failure is a failure in the endpoint's own machinery that it can't go on from, such as its process lock<br/>
   /// lost under it, or a peer answering discovery with this endpoint's own identity. On one, the endpoint stops at once, as<br/>
   /// <see cref="StopAsync"/> with a token already cancelled does: it retracts its address and stops sending and listening,<br/>
   /// it cancels active calls and inbox tries. An exactly-once endpoint releases its process lock once its work has ended. What it has received and not handled waits in its storage for its next start. What happens<br/>
   /// to the process is the application's to decide.</remarks>
   Task Stopped { get; }

   ///<summary>Stops the endpoint for good, driving its lifecycle phases in the reverse order of <see cref="StartAsync"/>: retract<br/>
   /// (the address is withdrawn from every declared announcer), stop sending, stop listening — then drains: every tessage<br/>
   /// already received finishes handling and every queued tevent observation runs, and an exactly-once endpoint releases its<br/>
   /// process lock, so the endpoint's next process can claim it. The container keeps serving until the endpoint is disposed.<br/>
   /// A stopped endpoint never starts again. Calling <see cref="StopAsync"/> again, even after <see cref="IAsyncDisposable.DisposeAsync"/>,<br/>
   /// joins the same stop. Once it ends, the call returns the outcome of <see cref="Stopped"/>.</summary>
   ///<remarks>Disposal stops an endpoint that has not stopped yet, so most callers never call this.<br/>
   /// It exists for a caller whose components are bound to one thread — a UI thread owning windows, say. Stopping awaits work<br/>
   /// that resumes on thread-pool threads, so a disposal that has to stop first disposes the container on whichever thread<br/>
   /// that work resumed on. Stopping first, then disposing from the thread that owns those components, begins the<br/>
   /// container's disposal on that thread instead, without awaiting anything before it.</remarks>
   ///<remarks>The whole endpoint has 30 seconds to drain. Cancelling <paramref name="cancellationToken"/> or a fatal<br/>
   /// failure ends the grace period early, signals active calls and inbox tries, and stops new inbox dispatch. If the work<br/>
   /// still owns resources five seconds later, the attempt throws <see cref="TimeoutException"/> naming the phase.<br/>
   /// <see cref="Stopped"/> stays pending until that work finishes. An exactly-once endpoint keeps its process lock<br/>
   /// throughout. Dispose again after <see cref="Stopped"/> finishes if an earlier disposal timed out.</remarks>
   ///<param name="cancellationToken">Ends the graceful drain and requests cancellation of handlers.</param>
   Task StopAsync(CancellationToken cancellationToken = default);

   ///<summary>Readiness: completes when this endpoint can reach a handler for every type in<br/>
   /// <paramref name="readinessTypes"/> — the framework-native replacement for the startup readiness probes applications<br/>
   /// used to hand-roll. Awaited on a started endpoint, at a moment of the application's own choosing — typically at<br/>
   /// startup, before opening traffic, front-loading the discovery wait that a waiting send would otherwise make the first<br/>
   /// unlucky caller pay; an orchestrator's readiness probe wires to it, and "not ready within patience → abort startup"<br/>
   /// surfaces a misdeployment once, at boot, instead of as every call timing out forever.</summary>
   ///<remarks>A handler is reachable when the endpoint itself serves the type — in-boundary, needing no discovery — or, per<br/>
   /// the type's kind, when an exactly-once tommand has a bindable receiver (a live handler, or the sole remembered one:<br/>
   /// known-but-down is served by the outbox waiting out the peer's absence) or a request/response type has exactly one live<br/>
   /// route: precisely the availability a send would not have to wait for. What readiness cannot cover — churn during<br/>
   /// operation, hours after it completed — is exactly what waiting sends absorb; the two compose. Waits at most<br/>
   /// <paramref name="patience"/> — null means the endpoint's declared handler-availability patience — then throws<br/>
   /// <see cref="EndpointNotReadyWithinPatienceException"/> naming every type still unavailable and what the endpoint's<br/>
   /// peer memory remembers about it.</remarks>
   ///<exception cref="ObjectDisposedException"><see cref="IAsyncDisposable.DisposeAsync"/> has been called on this endpoint.</exception>
   Task AwaitReadinessAsync(ReadinessTypes readinessTypes, TimeSpan? patience = null);
}
