- A database process lock's take measures its wait on the clock of the locks' container, the `TimeProvider` registered
  in it, rather than in real time, and still tries for the lock every 100 milliseconds in real time. A test whose
  container registers a `FakeTimeProvider` that it doesn't advance no longer times out waiting for a lock another
  process holds: its take waits until the lock is let go of, or the test advances the clock.
