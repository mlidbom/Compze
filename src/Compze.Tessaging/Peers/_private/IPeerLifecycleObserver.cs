using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

///<summary>Observes the peer lifecycle events the <see cref="IPeerRegistry"/> records — first contact and advertisement<br/>
/// replacement (see the advertisement lifecycle in <c>src/Compze.Tessaging/dev_docs/peers.md</c>). Registered as a component<br/>
/// set: each delivery tier that keeps tessages for peers contributes the observer that keeps what it holds consistent with<br/>
/// what the peer's advertisement declares — the outbox contributes one; an endpoint composing no such tier has none.</summary>
///<remarks>The registry notifies observers from inside <see cref="IPeerRegistry.RecordAdvertisementAsync"/>, consequences-first:<br/>
/// before the advertisement is persisted, with no ambient transaction — an observer opens transactions of its own — and always<br/>
/// before the peer's connection starts delivering, so an observer's reconciliation is complete before the connection's recovery<br/>
/// backlog is loaded. An observer's consequences must therefore tolerate a rerun: reconciliation runs again on the peer's every<br/>
/// later advertisement, which is also what heals a crash that separated an observer's committed consequences from the<br/>
/// advertisement save that was to follow.</remarks>
interface IPeerLifecycleObserver
{
   ///<summary>The registry did not know this peer until now — its first advertisement just recorded it. First contact is the<br/>
   /// boundary: binding requires the peer to be remembered, and remembering happens at this very recording — nothing can be<br/>
   /// owed a peer before it is first known — so an observer holding tessages already bound to it has proof of a broken<br/>
   /// invariant and fails loud with an assertion, never cleans up silently.</summary>
   Task PeerMetForTheFirstTimeAsync(RememberedPeer peer, CancellationToken cancellationToken);

   ///<summary>The peer's stored advertisement was replaced wholesale by a fresh fetch. A replacement that shrinks is the peer's<br/>
   /// own explicit declaration — an unsubscribe by the subscription's owner — and the observers keep what they hold for the<br/>
   /// peer consistent with it: tessages of renounced types must not be delivered to a peer that no longer serves them.</summary>
   ///<returns>Whether a consequence of this advertisement has committed to storage.</returns>
   Task<bool> PeerAdvertisementReplacedAsync(RememberedPeer previous, RememberedPeer current, CancellationToken cancellationToken);
}

static class PeerLifecycleObserverCE
{
   extension(IReadOnlyList<IPeerLifecycleObserver> @this)
   {
      ///<summary>Dispatches one recorded advertisement to every observer as the lifecycle event it is: first contact when the<br/>
      /// registry had no <paramref name="previous"/> advertisement for the peer, a wholesale replacement otherwise.</summary>
      internal async Task<CancellationToken> NotifyAdvertisementRecordedAsync(RememberedPeer? previous, RememberedPeer current, CancellationToken cancellationToken)
      {
         foreach(var observer in @this)
         {
            if(previous == null) await observer.PeerMetForTheFirstTimeAsync(current, cancellationToken).caf();
            else if(await observer.PeerAdvertisementReplacedAsync(previous, current, cancellationToken).caf())
               cancellationToken = CancellationToken.None; //Finish recording the advertisement whose consequences have already committed.
         }
         return cancellationToken;
      }
   }
}
