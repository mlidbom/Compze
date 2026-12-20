using Compze.Threading.Tasks;
using Compze.Threading.ResourceAccess;

namespace Compze.Hosting.AcrossMachines._private;

///<summary>One participant of a registry, as the <see cref="EndpointRegistryServer"/> serves it: the connection from one<br/>
/// <see cref="NetworkEndpointRegistry"/>. What the participant announces is in the registry for as long as the connection<br/>
/// lasts, and leaves it when the connection ends, however it ends.</summary>
sealed class RegistryParticipant
{
   readonly RegistryConnection _connection;
   readonly IAwaitableThreadShared<NamedRegistries> _registries;

   ///<summary>The participant at the other end of <paramref name="connection"/>, which stays its creator's to dispose.</summary>
   internal RegistryParticipant(RegistryConnection connection, IAwaitableThreadShared<NamedRegistries> registries)
   {
      _connection = connection;
      _registries = registries;
   }

   ///<summary>Receives announcements and sends membership updates until the connection ends<br/>
   /// or <paramref name="serverStops"/> is canceled.</summary>
   internal async Task ServeConnectionAsync(CancellationToken serverStops)
   {
      NamedRegistry? registry = null;
      try
      {
         var registryName = await _connection.ReceiveRegistryNameAsync(serverStops).caf();
         registry = _registries.Update(registries => registries.GetOrAdd(registryName));
         await RegistryConnection.RunDuplexAsync(sending: connectionEnds => SendMembershipUpdatesAsync(registry, connectionEnds),
                                                                         receiving: connectionEnds => ReceiveAnnouncementsAsync(registry, connectionEnds),
                                                                         serverStops).caf();
      }
      catch(IOException) //The connection ended, which is how a participant leaves: its registry was disposed or its process ended, and the connection closed with it, or its machine vanished and the operating system gave the connection up.
      {
      }
      catch(OperationCanceledException) when(serverStops.IsCancellationRequested) //The server stops, and its participants with it.
      {
      }
      finally
      {
         if(registry != null) _registries.Update(_ => registry.RemoveParticipantAnnouncements(this));
      }
   }

   async Task ReceiveAnnouncementsAsync(NamedRegistry registry, CancellationToken connectionEnds)
   {
      while(!connectionEnds.IsCancellationRequested)
      {
         var announcements = await _connection.ReceiveAnnouncementsAsync(connectionEnds).caf();
         _registries.Update(_ => registry.ReplaceParticipantAnnouncements(this, announcements));
      }
   }

   async Task SendMembershipUpdatesAsync(NamedRegistry registry, CancellationToken connectionEnds)
   {
      long? versionSent = null;
      while(!connectionEnds.IsCancellationRequested)
         versionSent = await SendNextMembershipVersionAsync(versionSent, registry, connectionEnds).caf();
   }

   ///<summary>Waits until the registry's membership is of another version than <paramref name="versionSent"/>, sends it, and<br/>
   /// returns the version it sent. Sends at once when nothing was sent before.</summary>
   async Task<long> SendNextMembershipVersionAsync(long? versionSent, NamedRegistry registry, CancellationToken connectionEnds)
   {
      var (membership, version) = await _registries.ReadWhenAsync(_ => registry.MembershipVersion != versionSent,
                                                                  _ => (registry.Membership, registry.MembershipVersion),
                                                                  connectionEnds).caf();
      await _connection.SendAnnouncementsAsync(membership, connectionEnds).caf();
      return version;
   }
}
