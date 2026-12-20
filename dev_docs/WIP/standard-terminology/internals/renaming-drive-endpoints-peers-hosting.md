# Endpoint, peer, administration and hosting terminology

[renaming-drive-endpoints-peers-hosting](pow:49e73499644cfb934c45192a1928ceeb) follows the [term sheet](../term-sheet.md).

## Peer discovery, handler availability and tessages in flight

| Before | After | Meaning |
|---|---|---|
| `_private.RememberedPeers` | `_private.KnownPeerMap` | In-memory index of known peers by endpoint id. |
| `HandlerAvailability.BindOfAReceiver` | `HandlerAvailability.ReceiverBinding` | Binds a tommand to one receiver at send time. |
| `HandlerAvailability.WaitForTheOneLiveRoute` | `HandlerAvailability.SingleLiveRouteWait` | Waits for exactly one live typermedia route. |
| `TessagesInFlightTracker.NonThreadSafeImplementation` | `TessagesInFlightTracker.TrackerState` | Delivery, handling and observation state under the tracker lock. |

- A **known peer** is discovered on its first advertisement and stays known while offline.
  The peer registry indexes subscriptions and handlers. The **handler map** describes local handlers.
- The **handler-availability timeout** limits the wait for a single handler.
  A tommand can bind to a sole known offline receiver.
- A failed **handling attempt** leaves the tessage in flight until handling ends.
  On disposal the testing host reports **unobserved handling failures**.
