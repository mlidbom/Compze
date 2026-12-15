namespace Compze.Tessaging.Endpoints.Discovery;

///<summary>An endpoint's way of announcing where it listens, so that other processes can find it — the write-side counterpart<br/>
/// of <see cref="IEndpointRegistry"/>, through which senders read the announced addresses.</summary>
///<remarks>An endpoint declares who it announces to in its composition (<c>AnnounceAddressTo(...)</c>, or <c>ParticipateIn(...)</c><br/>
/// for a registry with both faces); declaring none — a deployment whose<br/>
/// endpoints are found through a fixed address list — means nothing is announced. The announced address is the endpoint's one transport-server<br/>
/// address, serving every distributed capability the endpoint speaks. The endpoint announces in its announcing phase — after<br/>
/// its listening phase and before its sending phase — so an announced address is always one that is actually listening; it<br/>
/// retracts in the mirror phase, before its sending stops, so the address stops being advertised before anything goes deaf.</remarks>
public interface IEndpointAddressAnnouncer
{
   ///<summary>Announces that the endpoint listens at <paramref name="address"/>, replacing any address it announced before.</summary>
   void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address);

   ///<summary>Retracts <paramref name="address"/>, which the endpoint announced — what an endpoint does when it stops listening.<br/>
   /// An address announced for the endpoint since stays, such as that of a newer instance of the endpoint, started before this<br/>
   /// one stopped.</summary>
   void RetractEndpointAddress(EndpointId endpointId, EndpointAddress address);

   ///<summary>Retracts <paramref name="address"/> as <see cref="RetractEndpointAddress"/> does, telling those who look the endpoint up<br/>
   /// that a successor, a new instance of the endpoint, announces it within <paramref name="successorAnnouncesWithin"/>: until it does,<br/>
   /// or that time has passed, they wait for the successor rather than find the endpoint gone. What an endpoint does when it stops<br/>
   /// for a successor (<see cref="IEndpoint.HandOverToASuccessorAsync"/>).</summary>
   ///<remarks>An announcer that can't tell of a successor retracts the address, which is what this does unless an announcer does more.</remarks>
   void RetractEndpointAddressForASuccessor(EndpointId endpointId, EndpointAddress address, TimeSpan successorAnnouncesWithin)
   {
      //review-naming: RetractEndpointAddressForASuccessor, and its parameter successorAnnouncesWithin.
      RetractEndpointAddress(endpointId, address);
   }
}
