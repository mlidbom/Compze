namespace Compze.Tessaging.Endpoints.Discovery._internal;

///<summary>An <see cref="IEndpointAddressAnnouncer"/> that can announce an expected successor<br/>
/// when an endpoint retracts its address during <see cref="IEndpoint.HandOverToSuccessorAsync"/>.</summary>
interface IHandoverAwareEndpointAddressAnnouncer : IEndpointAddressAnnouncer
{
   ///<summary>Retracts <paramref name="address"/> and notifies the registry of an expected successor.<br/>
   /// Lookups wait for the successor up to <paramref name="successorAnnouncementTimeout"/>.</summary>
   void RetractEndpointAddressForSuccessor(EndpointId endpointId, EndpointAddress address, TimeSpan successorAnnouncementTimeout);
}
