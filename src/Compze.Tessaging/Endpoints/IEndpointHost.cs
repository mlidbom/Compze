using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Endpoints;

///<summary>
/// A convenience owning several <see cref="IEndpoint"/>s' lifecycles in one process: starting the host starts every
/// endpoint, disposing it disposes them. Endpoints are first-class — each drives its own phase ordering
/// (<see cref="IEndpoint.StartAsync"/>), and the host adds nothing an endpoint cannot do alone. There is no ordering
/// between the endpoints: whether co-hosted endpoints have discovered each other when <see cref="StartAsync"/> completes is
/// topology convergence, exactly as it is between processes — an application awaits what it needs through readiness,
/// waiting sends absorb the churn, and queue-while-down and <c>RequirePeers</c> hold one-way tessages for peers not yet
/// discovered.
///
/// Production code creates a host via <c>EndpointHost.Production.Create</c> (in Compze.Hosting); tests use
/// the testing host in Compze.Tessaging.Hosting.Testing.
///</summary>
///<remarks>Disposing the host disposes every endpoint, stopping those not yet stopped, and throws what their disposals throw<br/>
/// (see <see cref="IEndpoint"/>). What an endpoint's stop failed on is thrown only when the host's disposal stopped it. What an<br/>
/// endpoint's <see cref="IEndpoint.StopAsync"/> threw isn't thrown again, whether the application called it or a host's <see cref="StartAsync"/><br/>
/// that failed or was cancelled did, nor a fatal failure an endpoint stopped on by itself,<br/>
/// which <see cref="Stopped"/> reports. If an endpoint still has work running after its stop timed out, disposal reports<br/>
/// the timeout. The endpoint releases its resources on the thread pool once its work ends. The host releases its own<br/>
/// resources after every endpoint's disposal has ended. Disposing again awaits that release and reports any failures.</remarks>
public interface IEndpointHost : IAsyncDisposable
{
    ///<summary>Registers the endpoint an <see cref="IExactlyOnceEndpointDeclaration"/> declares, built in this host's<br/>
    /// <see cref="IEndpointEnvironment"/> (<see cref="IExactlyOnceEndpointDeclaration.Build"/>) — the declaration brings what<br/>
    /// the endpoint is, the host brings where it runs.</summary>
    ExactlyOnceEndpoint RegisterEndpoint(IExactlyOnceEndpointDeclaration declaration);

    ///<summary>Registers the endpoint an <see cref="IBestEffortEndpointDeclaration"/> declares, built in this host's<br/>
    /// <see cref="IEndpointEnvironment"/> (<see cref="IBestEffortEndpointDeclaration.Build"/>).</summary>
    BestEffortEndpoint RegisterEndpoint(IBestEffortEndpointDeclaration declaration);

    ///<summary>Registers the endpoint an <see cref="IExactlyOnceEndpointDeclaration"/> declares, built in<br/>
    /// <paramref name="environment"/> instead of this host's own — the composition for an endpoint whose environment differs<br/>
    /// from its co-hosted neighbors', usually a decorating <see cref="IEndpointEnvironment"/> wrapping the host's with an<br/>
    /// addition.</summary>
    ExactlyOnceEndpoint RegisterEndpoint(IExactlyOnceEndpointDeclaration declaration, IEndpointEnvironment environment);

    ///<summary>Registers the endpoint an <see cref="IBestEffortEndpointDeclaration"/> declares, built in <paramref name="environment"/> instead of this host's own.</summary>
    BestEffortEndpoint RegisterEndpoint(IBestEffortEndpointDeclaration declaration, IEndpointEnvironment environment);

    ///<summary>The endpoints registered with this host so far, in registration order.</summary>
    IReadOnlyList<IEndpoint> Endpoints { get; }

    ///<summary>Starts every registered endpoint (<see cref="IEndpoint.StartAsync"/>), each driving its own phase ordering; completes when all have started.</summary>
    ///<remarks>A start either completes with every endpoint started, or ends with none of them running. When endpoints fail to start, one or<br/>
    /// several, the start waits for each endpoint's start to end, and stops the endpoints that started, gracefully, as<br/>
    /// <see cref="IEndpoint.StopAsync"/> does: an endpoint whose start failed left nothing of itself running (<see cref="IEndpoint.StartAsync"/>).<br/>
    /// Then it throws an <see cref="AggregateException"/> of the failures to start, followed by any failures to stop. Its message names each<br/>
    /// endpoint that failed, with what it failed to do and the type of its failure, and .NET appends each failure's own message, in the same<br/>
    /// order: "Endpoint 'Hub' (…) failed to start with IOException. (The file is in use.)"</remarks>
    ///<remarks>Cancelling <paramref name="cancellationToken"/> before every endpoint has started stops every endpoint, those<br/>
    /// that had already started too, so that a cancelled start leaves none running: see <see cref="IEndpoint.StartAsync"/>.<br/>
    /// The start then throws an <see cref="OperationCanceledException"/> once they have stopped, or, when an endpoint failed to<br/>
    /// start or to stop, an <see cref="AggregateException"/> of those failures, whose message names them as above.</remarks>
    ///<param name="cancellationToken">Cancels the start, such as when the application is shut down while its endpoints start.</param>
    ///<exception cref="InvalidOperationException">It was called inside a transaction, which starting endpoints can't take part in. It<br/>
    /// throws before anything has started, and the host can then be started outside the transaction.</exception>
    Task StartAsync(CancellationToken cancellationToken = default);

    ///<summary>Reports the hosted endpoints' stop outcomes. If an endpoint reports a fatal failure while work is still<br/>
    /// running after its final join, the host faults this task as soon as it receives that report and requests that the<br/>
    /// other endpoints stop. Their cleanup can still be running when the caller observes the failure.</summary>
    ///<remarks>For other stop outcomes the host waits for all its endpoints and includes every endpoint failure.<br/>
    /// Disposal defers resource release for endpoints still stopping. A host never started completes this task on disposal.</remarks>
    Task Stopped { get; }
}
