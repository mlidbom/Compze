using Compze.Internals.Contracts;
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
   TimeSpan? _successorAnnouncementTimeout;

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
      AnnounceAddress(address);
   });

   ///<summary>Announces the endpoint's address again, unless it has been retracted.</summary>
   internal void ReannounceIfActive() => _monitor.Locked(() =>
   {
      if(_announcedAddress is {} address) AnnounceAddress(address);
   });

   ///<summary>Configures retraction to notify each <see cref="IHandoverAwareEndpointAddressAnnouncer"/><br/>
   /// of the expected successor. Has no effect after retraction.</summary>
   internal void ExpectSuccessor(TimeSpan successorAnnouncementTimeout) => _monitor.Locked(() => _successorAnnouncementTimeout = successorAnnouncementTimeout);

   ///<summary>Retracts the address and announces any expected successor (<see cref="ExpectSuccessor"/>).<br/>
   /// Reports each announcer to <paramref name="reportStopPhase"/> before retraction.</summary>
   internal void Retract(Action<string> reportStopPhase) => _monitor.Locked(() =>
   {
      if(_announcedAddress is not {} address) return;
      _announcedAddress = null;
      foreach(var announcer in _announcers)
      {
         reportStopPhase($"retracting its address in {announcer.GetType().Name}.{nameof(IEndpointAddressAnnouncer.RetractEndpointAddress)} on managed thread {Environment.CurrentManagedThreadId}");
         RetractAddress(announcer, address);
      }
   });

   void RetractAddress(IEndpointAddressAnnouncer announcer, EndpointAddress address)
   {
      if(_successorAnnouncementTimeout is {} successorAnnouncementTimeout && announcer is IHandoverAwareEndpointAddressAnnouncer handoverAnnouncer)
         handoverAnnouncer.RetractEndpointAddressForSuccessor(_endpoint, address, successorAnnouncementTimeout);
      else
         announcer.RetractEndpointAddress(_endpoint, address);
   }

   void AnnounceAddress(EndpointAddress address)
   {
      foreach(var announcer in _announcers)
         announcer.AnnounceEndpointAddress(_endpoint, address);
   }
}
