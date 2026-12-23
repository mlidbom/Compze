- **Fixed: a handler that sent a tommand to another endpoint while its own endpoint was stopping got the exception "router is
  stopped".** A stopping endpoint first closes its connections, and then finishes handling the tessages it has begun with. A
  handler that sent a tommand meanwhile failed, though the tommand only had to be stored. The tommand it was handling could
  be marked failed for it, and when what a nontransactional handler returned led to the send, the endpoint stopped on a fatal
  failure, and did the handler's work outside the database again at its next start. Now:
  - **When the endpoint knows which endpoint handles the tommand,** the send succeeds. The tommand is stored, and delivered at
    the endpoint's next start, once and in order. The next start may be that of another process that took the endpoint over.
  - **When it knows none,** the send throws `NoHandlerForTessageTypeException` at once, as it does while the endpoint runs, but
    without waiting any longer, since the endpoint can't discover one any more. The message says that the endpoint was stopping.
    What follows is the same as while it runs.
  - An endpoint that is stopped before it has discovered the endpoints it sends to can still fail in that second way. Its
    start completes before it necessarily has: await `IEndpoint.AwaitReadinessAsync` before you stop it, as in a test
    whose endpoints begin with empty databases.
    [Sending while the endpoint stops](https://compze.net/Compze/Tessaging/_docs/readiness-and-waiting-sends.html#sending-while-the-endpoint-stops)
