using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia._private;

namespace Compze.Tessaging.Typermedia.Client._private;

///<summary>An external client application's typermedia router — the static composition a client uses when it knows the<br/>
/// addresses it talks to (see <see cref="TypermediaClient.ConnectAsync"/>). An endpoint navigating other endpoints' typermedia routes<br/>
/// through its one router instead, which discovers endpoints dynamically.</summary>
interface ITypermediaClientRouter : ITypermediaRouting
{
    ///<summary>Connects to the one endpoint listening at <paramref name="endpointAddress"/> and registers routes for the typermedia<br/>
    /// types it advertises. Call once per known endpoint — a client may navigate several.</summary>
    Task ConnectAsync(EndpointAddress endpointAddress, CancellationToken cancellationToken);

    ///<summary>Connects as <see cref="ConnectAsync"/> does, waiting on the calling thread for the endpoint's advertisement: over<br/>
    /// named pipes and TCP it needs no thread-pool thread.</summary>
    void Connect(EndpointAddress endpointAddress, CancellationToken cancellationToken);

    void Start();
    void Stop();
}
