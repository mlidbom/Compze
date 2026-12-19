- **An exactly-once endpoint's start that waits for another process to hand the endpoint over now measures that wait,
  `HandsOverBetweenProcesses(waitingAtMost)`, on its clock,** the `TimeProvider` registered in its container, as its stop
  and its process lock's keepalive do. It still tries for the endpoint's lock every 100 milliseconds in real time. A
  test that registers a `FakeTimeProvider` and doesn't advance it no longer sees such a start give up: it waits until the
  running process lets the endpoint go.
