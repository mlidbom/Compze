using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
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
///<remarks>An exactly-once endpoint holds its process lock from its start until it is disposed: its disposal disposes its<br/>
/// container, then releases the lock. So another instance of the endpoint, in another process or in this one, claims it only<br/>
/// once nothing of this one is left, such as a memory image state store holding its tables. To start the endpoint anew in the<br/>
/// same process, dispose the instance that ran it first.</remarks>
///<remarks>Once the stop finishes, disposal throws what the stop failed on only when disposal itself stopped the endpoint.<br/>
/// A failure that <see cref="StopAsync"/> threw, or that <see cref="Stopped"/><br/>
/// reported of a fatal failure the endpoint stopped on by itself, isn't thrown again when the endpoint is disposed. Disposal<br/>
/// always throws what nothing else reports: a failure releasing the endpoint's resources, failures on background threads, a<br/>
/// fatal failure reported after the endpoint stopped, and what the stop failed on after <see cref="Stopped"/> reported a fatal<br/>
/// failure while work was still running.</remarks>
///<remarks>If disposal finds work still running after the stop timed out, it throws the <see cref="TimeoutException"/>.<br/>
/// The endpoint keeps the work's resources alive and releases them on the thread pool once the stop finishes.<br/>
/// A later <see cref="IAsyncDisposable.DisposeAsync"/> awaits that same release and throws what it failed on.<br/>
/// The endpoint also logs the failure, since its owner may never dispose again.</remarks>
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
   ///<remarks>A start either completes with the endpoint started, or ends with nothing of it left running. Cancelling<br/>
   /// <paramref name="cancellationToken"/> before the start completes stops the endpoint, as <see cref="StopAsync"/> does when given<br/>
   /// a cancelled token: its address is retracted, its transport stops listening, what its inbox has not finished handling is<br/>
   /// handled at its next start. The start throws once that stop has ended. An exactly-once endpoint then holds its process lock<br/>
   /// until it is disposed, as after any stop. A start that fails once it has claimed the endpoint, such as<br/>
   /// when its first discovery cannot read its registry, stops it the same way, gracefully unless <paramref name="cancellationToken"/> is<br/>
   /// cancelled, then throws the failure. An endpoint that stops on a fatal failure of its own machinery while the start runs<br/>
   /// (<see cref="Stopped"/>) ends the start too: the start throws once the endpoint has stopped, with an exception that says so, whose<br/>
   /// inner exception is what <see cref="Stopped"/> faults with. A stopped endpoint never starts again: build a new one from its<br/>
   /// declaration. A start whose claim is rejected, such as with <see cref="EndpointAlreadyRunningInAnotherProcessException"/>, acquired<br/>
   /// nothing and stops nothing: the endpoint can be started again.</remarks>
   ///<remarks>An exactly-once endpoint that hands over between processes<br/>
   /// (<see cref="ExactlyOnceEndpointBuilder.EnableProcessHandover"/>) claims itself by requesting the endpoint from the process that runs it, if<br/>
   /// one does, and waits for it, as long as it declares. Once an exactly-once endpoint is claimed and its storage is<br/>
   /// ready, and before it handles anything or listens, it runs the work its declaration gives with<br/>
   /// <see cref="ExactlyOnceEndpointBuilder.OnClaimed"/>. Should another process request it once it is claimed, before the<br/>
   /// start completes, it hands itself over to that process at once, without running the work declared with<br/>
   /// <see cref="ExactlyOnceEndpointBuilder.OnHandoverRequested"/>: the start throws an exception that says so, and<br/>
   /// <see cref="Stopped"/> completes once the handover has ended.</remarks>
   ///<param name="cancellationToken">Cancels the start, such as when the application is shut down while its endpoints start.</param>
   ///<exception cref="InvalidOperationException">It was called inside a transaction, which starting an endpoint can't take part in. It<br/>
   /// throws before anything has started, and the endpoint can then be started outside the transaction. It throws this too for<br/>
   /// an endpoint that has stopped.</exception>
   ///<exception cref="ObjectDisposedException"><see cref="IAsyncDisposable.DisposeAsync"/> has been called on this endpoint.</exception>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the endpoint had<br/>
   /// started, and the endpoint has stopped; or a stop that the application requested meanwhile, by a call of <see cref="StopAsync"/> or a<br/>
   /// disposal, interrupted the start.</exception>
   ///<exception cref="TimeoutException">The stop of a cancelled start still had work running five seconds after it was cancelled:<br/>
   /// see <see cref="StopAsync"/>.</exception>
   Task StartAsync(CancellationToken cancellationToken = default);

   ///<summary>Reports the endpoint's stop. On an ordinary stop it completes after cleanup. If a fatal failure occurs<br/>
   /// and work outlives the five-second final join, it faults immediately with the fatal failure, the timeout, and<br/>
   /// the phase still running. A fatal failure arriving after the join expires is reported at once too.</summary>
   ///<remarks>The exception describes process ownership at the time of the report. An exactly-once endpoint with live<br/>
   /// writers retains its process lock and their scopes while they finish. Loss of the database connection holding<br/>
   /// the lock is itself a possible fatal failure. Unhandled tessages stay in storage for the next start.</remarks>
   ///<remarks>A fatal failure the endpoint stopped on by itself is reported here alone: disposing the endpoint doesn't throw<br/>
   /// it again.</remarks>
   ///<remarks>An exactly-once endpoint that hands itself over to another process, as one declared with<br/>
   /// <see cref="ExactlyOnceEndpointBuilder.EnableProcessHandover"/> does when one requests it, runs the work declared with<br/>
   /// <see cref="ExactlyOnceEndpointBuilder.OnHandoverRequested"/>, stops as <see cref="StopAsync"/> does, disposes its container,<br/>
   /// then releases its process lock: this completes after all of it, so an application can end its process on it. What that work threw and<br/>
   /// what the stop fails on are reported here alone, as for a fatal failure. Disposing the<br/>
   /// endpoint afterwards disposes nothing more, and throws only what disposal always throws, such as failures on background threads.<br/>
   /// The container's disposal and the release have two minutes of their own, apart from the stop's 30 seconds to drain: a handover<br/>
   /// that takes longer is logged as it overruns, holds the lock until its disposal has ended, and then faults this with a<br/>
   /// <see cref="TimeoutException"/>. Once the stop is forced, by a cancelled token or a fatal failure, the handover has no more than<br/>
   /// the five-second final join, as the stop's other work has: a fatal failure during a slow disposal then faults this at once.</remarks>
   Task Stopped { get; }

   ///<summary>Stops the endpoint for good, driving its lifecycle phases in the reverse order of <see cref="StartAsync"/>: retract<br/>
   /// (the address is withdrawn from every declared announcer), stop sending, stop listening — then drains: every tessage<br/>
   /// already received finishes handling and every queued tevent observation runs. The container keeps serving until the endpoint<br/>
   /// is disposed, and an exactly-once endpoint holds its process lock until then: its disposal releases it, after its container's.<br/>
   /// A stopped endpoint never starts again. Calling <see cref="StopAsync"/> again, even after <see cref="IAsyncDisposable.DisposeAsync"/>,<br/>
   /// joins the same stop. After cleanup the call reports its final outcome, including any later failures. What the stop<br/>
   /// failed on, the call throws, and disposing the endpoint once the stop has ended doesn't throw it again.</summary>
   ///<remarks>Disposal stops an endpoint that has not stopped yet, so most callers never call this.<br/>
   /// It exists for a caller whose components are bound to one thread — a UI thread owning windows, say. Stopping awaits work<br/>
   /// that resumes on thread-pool threads, so a disposal that has to stop first disposes the container on whichever thread<br/>
   /// that work resumed on. Stopping first, then disposing from the thread that owns those components, begins the<br/>
   /// container's disposal on that thread instead, without awaiting anything before it. This requires the stop to have<br/>
   /// finished. If disposal times out, even components bound to one thread are disposed on the thread pool.</remarks>
   ///<remarks>A handler that the stop waits for can still send tommands to other endpoints. A tommand whose handler the endpoint knows<br/>
   /// is stored, and delivered at the endpoint's next start. Any other throws a<br/>
   /// <see cref="TessageBus.Exceptions.NoHandlerForTessageTypeException"/> at once, since the endpoint discovers no other endpoint any<br/>
   /// more. So let the endpoint discover the endpoints it sends to before stopping it: <see cref="AwaitReadinessAsync"/>.</remarks>
   ///<remarks>Work that the stop waits for outside a transaction, such as a tevent observer, can still send tueries and typermedia<br/>
   /// tommands to the endpoints that were connected as the stop ended the discovery of others. The stop waits for their results. A call<br/>
   /// that no such endpoint handles throws a <see cref="Typermedia.Client.NoHandlerForTypermediaTypeException"/> at once. Once the stop<br/>
   /// has ended, every call to another endpoint throws an <see cref="InvalidOperationException"/>.</remarks>
   ///<remarks>Once its inbox has drained, the stop closes the endpoint to every unit of work that would begin publishing a tevent<br/>
   /// or sending a tommand through it, and waits for those that began before to commit or roll back: what they commit is observed,<br/>
   /// and written before the endpoint gives up its process lock. From then on, such a unit of work is rejected with an<br/>
   /// <see cref="InvalidOperationException"/> naming the endpoint, at the publish or the send, so it rolls back; a strictly local<br/>
   /// tommand through <see cref="Compze.Tessaging.Typermedia.IIndependentLocalTypermediaNavigator"/> is rejected before its handler runs.<br/>
   /// So stop the work that runs through the endpoint, or let it end, before stopping the endpoint: the stop waits for a unit of work<br/>
   /// that has begun publishing or sending, however long it takes, within the 30 seconds below. The container still resolves and<br/>
   /// runs tueries.</remarks>
   ///<remarks>An exactly-once endpoint that hands itself over to another process stops itself, without this being called: there, stop that<br/>
   /// work in the work declared with <see cref="ExactlyOnceEndpointBuilder.OnHandoverRequested"/>, which the endpoint runs when<br/>
   /// requested to hand over, before it stops.</remarks>
   ///<remarks>The whole endpoint has 30 seconds to drain. Cancelling <paramref name="cancellationToken"/> or a fatal<br/>
   /// failure ends the grace period early, signals active calls and inbox handling attempts, and stops new inbox dispatch. If the work<br/>
   /// still owns resources five seconds later, the disposal of its container in a handover to another process included, the<br/>
   /// attempt throws <see cref="TimeoutException"/> naming the phase.<br/>
   /// A fatal failure faults <see cref="Stopped"/> at that point. Stopping continues while the work holds its scopes.<br/>
   /// A timeout here alone leaves the container open. If disposal is requested while that work still runs, the endpoint<br/>
   /// releases its resources automatically once the work ends.</remarks>
   ///<param name="cancellationToken">Ends the graceful drain and requests cancellation of handlers.</param>
   ///<exception cref="InvalidOperationException">It was called in a unit of work that has published or sent through the endpoint,<br/>
   /// which the stop would wait for, and which can't end before the stop does. It throws at once, and the endpoint goes on<br/>
   /// running. Disposing the endpoint in such a unit of work throws the same way, and disposes nothing.</exception>
   Task StopAsync(CancellationToken cancellationToken = default);

   ///<summary>Stops the endpoint for good, as <see cref="StopAsync"/> does, for a successor: a new instance of the endpoint, in this<br/>
   /// process or another, that announces it within <paramref name="successorAnnouncementTimeout"/>, as when an application restarts to<br/>
   /// update itself. The stop retracts the address notifying the registries the endpoint announced to that the successor is coming,<br/>
   /// so a client that looks the endpoint up meanwhile waits for the successor rather than find the endpoint gone, such as a client<br/>
   /// that connects a <see cref="Typermedia.Client.TypermediaClient"/> through <c>InterprocessEndpointRegistry.GetAddressAsync</c>.</summary>
   ///<remarks>The handover ends when the successor announces the endpoint, or once <paramref name="successorAnnouncementTimeout"/> has<br/>
   /// passed since the retraction: a successor that never comes, as when its process fails to start, keeps clients waiting that long<br/>
   /// and no longer. Called once a stop has retracted the address, it joins that stop and notifies the registries of no successor.</remarks>
   ///<remarks>The same-machine registry, <c>InterprocessEndpointRegistry</c>, records that a successor is coming. Another registry, such as the<br/>
   /// across-machines one, has the address retracted as <see cref="StopAsync"/> does.</remarks>
   ///<remarks>A successor that starts before this instance stops needs none of it: its announcement replaces this instance's address,<br/>
   /// and the stop leaves the successor listed. An exactly-once endpoint that hands over between processes<br/>
   /// (<see cref="ExactlyOnceEndpointBuilder.EnableProcessHandover"/>) notifies the registries of its successor by itself when requested to hand over.</remarks>
   ///<param name="successorAnnouncementTimeout">How long after the retraction the successor announces the endpoint at the latest. Positive and finite.</param>
   ///<param name="cancellationToken">Ends the graceful drain, as for <see cref="StopAsync"/>.</param>
   ///<exception cref="InvalidOperationException">As for <see cref="StopAsync"/>.</exception>
   Task HandOverToSuccessorAsync(TimeSpan successorAnnouncementTimeout, CancellationToken cancellationToken = default);

   ///<summary>Readiness: completes when this endpoint can reach a handler for every type in<br/>
   /// <paramref name="readinessTypes"/> — the framework-native replacement for the startup readiness probes applications<br/>
   /// used to hand-roll. Awaited on a started endpoint, at a moment of the application's own choosing — typically at<br/>
   /// startup, before opening traffic, front-loading the discovery wait that a waiting send would otherwise make the first<br/>
   /// unlucky caller pay; an orchestrator's readiness probe wires to it, and "not ready within the timeout → abort startup"<br/>
   /// surfaces a misdeployment once, at boot, instead of as every call timing out forever.</summary>
   ///<remarks>A handler is reachable when the endpoint itself serves the type — in-boundary, needing no discovery — or, per<br/>
   /// the type's kind, when an exactly-once tommand has a bindable receiver (a live handler, or the sole known one:<br/>
   /// known-but-down is served by the outbox waiting out the peer's absence) or a request/response type has exactly one live<br/>
   /// route: precisely the availability a send would not have to wait for. What readiness cannot cover — churn during<br/>
   /// operation, hours after it completed — is exactly what waiting sends absorb; the two compose. Waits at most<br/>
   /// <paramref name="timeout"/> — null means the endpoint's declared handler-availability timeout — then throws<br/>
   /// <see cref="EndpointNotReadyException"/> naming every type still unavailable, and whether a known peer serves<br/>
   /// it.</remarks>
   ///<param name="readinessTypes">The types whose handlers must be reachable.</param>
   ///<param name="cancellationToken">Ends the wait, such as when an orchestrator's readiness probe gives up. The endpoint<br/>
   /// goes on running, and readiness can be awaited again.</param>
   ///<param name="timeout">How long to wait at most: null waits the endpoint's declared handler-availability timeout.</param>
   ///<exception cref="ObjectDisposedException"><see cref="IAsyncDisposable.DisposeAsync"/> has been called on this endpoint.</exception>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before every handler was reachable.</exception>
#pragma warning disable CA1068 // Magnus, topic 70 (2026-12-02): callers pass the optional timeout more rarely than the cancellation token.
   Task AwaitReadinessAsync(ReadinessTypes readinessTypes, CancellationToken cancellationToken = default, TimeSpan? timeout = null);
#pragma warning restore CA1068
}
