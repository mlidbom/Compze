namespace Compze.Tessaging.Endpoints.Discovery._internal;

///<summary>An <see cref="IEndpointAddressAnnouncer"/> that can tell those who look an endpoint up that a successor, a new instance of<br/>
/// the endpoint, is coming: what an endpoint that stops for a successor (<see cref="IEndpoint.HandOverToASuccessorAsync"/>) retracts its<br/>
/// address through. An announcer that isn't one has the address retracted plainly.</summary>
interface IEndpointAddressAnnouncerTellingOfASuccessor : IEndpointAddressAnnouncer
{
   ///<summary>Retracts <paramref name="address"/> as <see cref="IEndpointAddressAnnouncer.RetractEndpointAddress"/> does, and tells<br/>
   /// those who look the endpoint up that a successor announces it within <paramref name="successorAnnouncesWithin"/>: until it does,<br/>
   /// or that time has passed, they wait for the successor rather than find the endpoint gone.</summary>
   void RetractEndpointAddressForASuccessor(EndpointId endpointId, EndpointAddress address, TimeSpan successorAnnouncesWithin);
}
