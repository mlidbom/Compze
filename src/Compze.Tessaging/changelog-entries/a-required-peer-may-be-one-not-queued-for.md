- **An exactly-once endpoint can declare the same endpoint in both `RequiredPeers` and `UnqueuedPeers`,** and with both
  `EndpointBuilder.RequirePeers` and `EndpointBuilder.DoNotQueueTeventsFor`, in either order. Until now that failed as the endpoint was built.
  - **What it means:** exactly-once tevents are held for that endpoint until it is discovered, as for any required one. Best-effort
    tevents are neither held nor queued for it. They reach it only while it is connected.
  - **When to use it:** for an endpoint that must get every exactly-once tevent, but reads the current state of the rest when it
    returns. Without the second declaration, best-effort tevents queue up in memory for as long as it is away, and at 10,000 of them publishing fails.
  - **A best-effort endpoint still can't declare both.** It publishes no exactly-once tevents, so nothing would be held for the other endpoint. The
    error now says what to do.
