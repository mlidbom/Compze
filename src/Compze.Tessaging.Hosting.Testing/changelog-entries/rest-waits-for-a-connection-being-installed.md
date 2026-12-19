- **Fixed: the host's disposal and `TestingEndpointHost.AwaitEndpointsAtRestAsync` could declare the endpoints at rest while an
  endpoint was still installing its connection to a peer it had just met.** What the endpoint published meanwhile fanned out to the
  peer, and was left undelivered as the host stopped, until the endpoint's next start. The wait now includes each such connection,
  until its delivery has started.
