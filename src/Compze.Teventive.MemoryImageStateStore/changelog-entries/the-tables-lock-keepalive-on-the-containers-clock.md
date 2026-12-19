- **A store kept in the domain database's tables pings the session holding its lock on the tables every 30 seconds on the
  container's clock,** the `TimeProvider` registered in it, rather than in real time. A test that registers a
  `FakeTimeProvider` brings the next ping on by advancing it.
