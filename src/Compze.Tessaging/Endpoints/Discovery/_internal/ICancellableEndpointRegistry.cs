namespace Compze.Tessaging.Endpoints.Discovery._internal;

///<summary>An <see cref="IEndpointRegistry"/> whose membership read can be interrupted while it waits for another process.</summary>
interface ICancellableEndpointRegistry : IEndpointRegistry
{
   IEnumerable<EndpointAddress> ReadServerEndpointAddresses(CancellationToken cancellationToken);
}
