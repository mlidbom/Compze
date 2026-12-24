using Compze.Hosting.AcrossMachines;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging.IntegrationSpecifications.AcrossMachines;

///<summary>What the specifications of <see cref="NetworkEndpointRegistry"/> need of it that it has no reason to offer anyone else.</summary>
static class NetworkEndpointRegistryTestingExtensions
{
   static readonly TimeSpan MembershipTimeout = TimeSpan.FromSeconds(20);
   static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

   extension(NetworkEndpointRegistry @this)
   {
      ///<summary>Waits for the listed addresses to match <paramref name="addresses"/>.<br/>
      /// Returns the sorted snapshot even on timeout so the assertion can report the difference.</summary>
      internal IReadOnlyList<EndpointAddress> AwaitListedAddresses(params EndpointAddress[] addresses)
      {
         var deadline = DateTime.UtcNow + MembershipTimeout;
         while(true)
         {
            var listed = @this.ServerEndpointAddresses.OrderBy(it => it.Uri.AbsoluteUri, StringComparer.Ordinal).ToList();
            if(listed.ToHashSet().SetEquals(addresses) || DateTime.UtcNow >= deadline) return listed;
            @this.AwaitPossibleMembershipChange(PollInterval, CancellationToken.None);
         }
      }
   }
}
