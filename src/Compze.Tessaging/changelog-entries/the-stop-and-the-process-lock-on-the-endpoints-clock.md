- **An endpoint's stop, and its process lock's keepalive, now pass on the endpoint's clock, the `TimeProvider` registered
  in its container:** the stop's 30-second grace, its 5-second final join once forced, and a hand-over's 2-minute budget,
  as well as the process lock's ping of its database session every 30 seconds. With no clock registered, they pass in real
  time as before. A test that registers a `FakeTimeProvider` brings them on by advancing it, and must advance it for a
  stop that overruns to be forced or to time out.
