- **A store kept in the domain database's tables measures its first load's wait for another memory image to release them
  on the container's clock,** the `TimeProvider` registered in it, rather than in real time. A test that registers a
  `FakeTimeProvider` and doesn't advance it no longer sees that wait time out.
