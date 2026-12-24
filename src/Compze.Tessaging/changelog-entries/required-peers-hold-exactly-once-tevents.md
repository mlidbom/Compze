- **`RequiredPeers`, and `EndpointBuilder.RequirePeers`, hold exactly-once tevents too.** Until now they held only best-effort
  tevents. An exactly-once tevent published before a subscriber was first discovered wasn't stored for it, required or not, so
  that subscriber never got it. Now, each time an exactly-once endpoint starts, it stores every exactly-once tevent it
  publishes for each endpoint it requires, until it has discovered that endpoint. Then it delivers those that the endpoint
  subscribes to, in order, and deletes the rest.
  - **What it gives an application:** an endpoint can publish as soon as it has started, whether or not its subscribers are
    there. A subscriber deployed for the first time, or in a version that subscribes to more, gets what was published
    since the publisher started. Code that waited for the first contact with a subscriber before it published can require the subscriber instead.
  - **What decides:** the first discovery of the required endpoint after the publisher's start. When both are
    replaced by new versions, the publisher can discover the subscriber's old version first, and what only the
    new one subscribes to isn't delivered to it. Replace the subscriber first when that matters. The page *Delivery guarantees* says more,
    under *Required endpoints*.
  - **What an endpoint that already requires others notices:** while a required endpoint is away after a restart of the publisher, the outbox
    stores what it otherwise wouldn't. Nothing limits how much, so require only endpoints that will come. The log says at the start how many
    tevents are held for each, and warns at 1,000 and at each tenfold of that.
  - **Existing databases:** there is nothing to do. Each exactly-once endpoint gets two new tables as it starts,
    `«Name»_OutboxHeldTevents` and `«Name»_OutboxHeldTeventTypeClosures`. The other tables, and what the endpoints send each
    other, are unchanged.
  - **Going back to an earlier version** is safe only when nothing is held. An earlier version would deliver held tevents that the endpoint never
    subscribed to, and would stop when it discovers an endpoint that it had never met. So first have the publisher discover the
    endpoints it requires. Or, if what is held may be lost, stop every process of the publisher, and execute this in its domain database, here
    for an endpoint named `Orders`:

    ```sql
    -- What is held, and for which endpoints. Nothing more is needed if this lists none.
    SELECT EndpointId, COUNT(*) AS Tevents FROM Orders_OutboxHeldTevents GROUP BY EndpointId;

    DELETE FROM Orders_OutboxTessageDispatching
    WHERE EXISTS (SELECT 1 FROM Orders_OutboxHeldTevents h
                  WHERE h.EndpointId = Orders_OutboxTessageDispatching.EndpointId
                    AND h.TessageId = Orders_OutboxTessageDispatching.TessageId);
    DELETE FROM Orders_OutboxHeldTevents;
    DELETE FROM Orders_OutboxTessages
    WHERE NOT EXISTS (SELECT 1 FROM Orders_OutboxTessageDispatching d WHERE d.TessageId = Orders_OutboxTessages.TessageId);
    ```
- **The error of an endpoint that can't start without a deleted tessage type says how many of the tevents are held** for an endpoint
  that is required and not discovered yet, which may not subscribe to them. The SQL it gives deletes those too.
