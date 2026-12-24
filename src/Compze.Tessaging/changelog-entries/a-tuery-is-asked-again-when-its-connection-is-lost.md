- **A tuery no longer fails when its connection is lost.** It concerns a tuery from one endpoint to another that is on its way, or
  being executed, when the other endpoint's process stops, is killed or can't be reached any more. Until now, the call failed
  with a `TessageOutcomeUnknownException`. The calling endpoint now asks again, since a tuery only reads: the same process if it is
  still there, and otherwise the endpoint's next process, for which it waits within the handler-availability timeout.
- **A tuery's handler can therefore run twice for one call,** and the first run may still be going when the second begins. So it must
  only read. A handler of a tuery that changes something belongs to a tommand instead.
- **What this changes for code that calls another endpoint:**
  - A tuery is asked again only once for each call, and only for a lost connection. A handler's failure, a deadline that expires, a
    cancellation, and an unknown outcome that the other endpoint itself reports end the call as before.
  - If the connection is lost a second time, or no next process comes in time, the call fails with a
    `TessageOutcomeUnknownException`, as before. In the second case, that is up to 30 seconds later than before, unless the
    handler-availability timeout is declared otherwise, and its `InnerException` is the `NoHandlerForTypermediaTypeException` that says
    which endpoint is down.
  - A typermedia tommand is never sent again once it may have been executed: its caller gets the `TessageOutcomeUnknownException` at
    once, as before.
  - `TypermediaClient` is unchanged. It connects to the addresses it is given, and asks nothing again.
