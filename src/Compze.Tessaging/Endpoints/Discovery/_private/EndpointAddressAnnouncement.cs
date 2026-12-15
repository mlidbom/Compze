using Compze.Contracts;
using Compze.Tessaging.Endpoints.Discovery._internal;
using Compze.Threading;

namespace Compze.Tessaging.Endpoints.Discovery._private;

///<summary>An endpoint's announcement of the address it listens at, to every <see cref="IEndpointAddressAnnouncer"/> it<br/>
/// declared. The endpoint makes it in its announcing phase and retracts it in the first phase of its stop. In between, the<br/>
/// endpoint's router makes it again when a registry lists an older instance of the endpoint, so that the registry lists this<br/>
/// one instead.</summary>
///<remarks>Announcing again and retracting exclude each other, so that an announcement made again never lands after the<br/>
/// retraction, and lists an endpoint that is stopping.</remarks>
sealed class EndpointAddressAnnouncement
{
   readonly IMonitor _monitor = IMonitor.New();
   readonly EndpointId _endpoint;
   readonly IReadOnlyList<IEndpointAddressAnnouncer> _announcers;
   EndpointAddress? _announcedAddress;
   TimeSpan? _successorAnnouncesWithin;

   internal EndpointAddressAnnouncement(EndpointId endpoint, IReadOnlyList<IEndpointAddressAnnouncer> announcers)
   {
      _endpoint = endpoint;
      _announcers = announcers;
   }

   ///<summary>Whether the endpoint's address is announced: <see cref="Announce"/> has run, and <see cref="Retract"/> has not.</summary>
   internal bool IsAnnounced => _monitor.Locked(() => _announcedAddress != null);

   ///<summary>Announces that the endpoint listens at <paramref name="address"/>.</summary>
   internal void Announce(EndpointAddress address) => _monitor.Locked(() =>
   {
      State.Assert(_announcedAddress == null, $"The address of endpoint {_endpoint} is already announced.");
      _announcedAddress = address;
      AnnounceTheAddress(address);
   });

   ///<summary>Announces the endpoint's address again, unless it has been retracted.</summary>
   internal void AnnounceAgainUnlessRetracted() => _monitor.Locked(() =>
   {
      if(_announcedAddress is {} address) AnnounceTheAddress(address);
   });

   ///<summary>Has the retraction, when it comes, tell each announcer that can (<see cref="IEndpointAddressAnnouncerTellingOfASuccessor"/>)<br/>
   /// that a successor of the endpoint announces it within <paramref name="successorAnnouncesWithin"/>. Once the address is retracted, it<br/>
   /// tells of nothing.</summary>
   internal void ExpectASuccessorWithin(TimeSpan successorAnnouncesWithin) => _monitor.Locked(() => _successorAnnouncesWithin = successorAnnouncesWithin);

   ///<summary>Retracts the endpoint's address, if it was announced, telling of a successor if one is expected<br/>
   /// (<see cref="ExpectASuccessorWithin"/>). <paramref name="reportStopPhase"/> is told of each announcer before it is asked to retract.</summary>
   internal void Retract(Action<string> reportStopPhase) => _monitor.Locked(() =>
   {
      if(_announcedAddress is not {} address) return;
      _announcedAddress = null;
      foreach(var announcer in _announcers)
      {
         reportStopPhase($"retracting its address in {announcer.GetType().Name}.{nameof(IEndpointAddressAnnouncer.RetractEndpointAddress)} on managed thread {Environment.CurrentManagedThreadId}");
         RetractTheAddress(announcer, address);
      }
   });

   void RetractTheAddress(IEndpointAddressAnnouncer announcer, EndpointAddress address)
   {
      if(_successorAnnouncesWithin is {} successorAnnouncesWithin && announcer is IEndpointAddressAnnouncerTellingOfASuccessor tellingOfASuccessor)
         tellingOfASuccessor.RetractEndpointAddressForASuccessor(_endpoint, address, successorAnnouncesWithin);
      else
         announcer.RetractEndpointAddress(_endpoint, address);
   }

   void AnnounceTheAddress(EndpointAddress address)
   {
      foreach(var announcer in _announcers)
         announcer.AnnounceEndpointAddress(_endpoint, address);
   }
}
