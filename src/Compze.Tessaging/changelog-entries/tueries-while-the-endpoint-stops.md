- **Fixed: a tuery or a typermedia tommand sent to another endpoint while its own endpoint was stopping got the exception
  "router is stopped".** It concerned work outside transactions that the stop waits for, mostly tevent observers. An observer's
  failure isn't retried, so what it was doing was never done. Now:
  - **When the endpoint that handles it was connected as the stop ended the discovery of other endpoints,** the call goes
    through, and the stop waits for its result, within its 30 seconds. If the other endpoint has stopped too, the call fails at once.
  - **Otherwise,** the call throws `NoHandlerForTypermediaTypeException` at once, or `MultipleHandlersForTypermediaTypeException` when
    several connected endpoints handle it. The message says that the endpoint was stopping. A call that was already waiting for a
    handler fails the same way.
  - **Once the endpoint has stopped,** a call throws an `InvalidOperationException`, as before. Its message now says so.
- The messages of `NoHandlerForTessageTypeException`, `NoHandlerForTypermediaTypeException` and
  `MultipleHandlersForTypermediaTypeException` are worded differently. They still say what was missing, how long the send waited, and
  which endpoints are known.
