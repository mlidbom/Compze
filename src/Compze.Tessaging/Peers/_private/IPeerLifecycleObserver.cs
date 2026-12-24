using Compze.Threading.Tasks;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

///<summary>Observes first discovery and subsequent advertisement replacements in <see cref="IPeerRegistry"/>.<br/>
/// The outbox uses these notifications to reconcile pending deliveries before loading the connection backlog.</summary>
/// <remarks>Observers run without an ambient transaction: before the registry stores the advertisement, and again once it is in<br/>
/// effect (<see cref="AdvertisementInEffectAsync"/>). Both must tolerate repetition if the process crashes after an observer commits.</remarks>
interface IPeerLifecycleObserver
{
   ///<summary>The first advertisement for <paramref name="peer"/>. Only known peers can be bound as receivers,<br/>
   /// so any earlier binding to this peer violates that invariant.</summary>
   Task PeerDiscoveredAsync(KnownPeer peer, CancellationToken cancellationToken);

   ///<summary>Reconciles pending deliveries with the new advertisement. A peer that removed a subscription<br/>
   /// must no longer receive tessages for it.</summary>
   ///<returns>Whether a consequence of this advertisement has committed to storage.</returns>
   Task<bool> PeerAdvertisementReplacedAsync(KnownPeer previous, KnownPeer current, CancellationToken cancellationToken);

   ///<summary>The registry has stored the latest advertisement of <paramref name="peer"/>, and gives it to whoever asks. No connection<br/>
   /// made to the peer by that advertisement delivers anything until this has completed.</summary>
   Task AdvertisementInEffectAsync(KnownPeer peer, CancellationToken cancellationToken);
}

static class PeerLifecycleObserverMI
{
   extension(IReadOnlyList<IPeerLifecycleObserver> @this)
   {
      ///<summary>Dispatches one recorded advertisement to every observer as the lifecycle event it is: first contact when the<br/>
      /// registry had no <paramref name="previous"/> advertisement for the peer, a wholesale replacement otherwise.</summary>
      internal async Task<CancellationToken> NotifyAdvertisementRecordedAsync(KnownPeer? previous, KnownPeer current, CancellationToken cancellationToken)
      {
         foreach(var observer in @this)
         {
            if(previous == null) await observer.PeerDiscoveredAsync(current, cancellationToken).caf();
            else if(await observer.PeerAdvertisementReplacedAsync(previous, current, cancellationToken).caf())
               cancellationToken = CancellationToken.None; //Finish recording the advertisement whose consequences have already committed.
         }
         return cancellationToken;
      }

      internal async Task NotifyAdvertisementInEffectAsync(KnownPeer peer, CancellationToken cancellationToken)
      {
         foreach(var observer in @this) await observer.AdvertisementInEffectAsync(peer, cancellationToken).caf();
      }
   }
}
