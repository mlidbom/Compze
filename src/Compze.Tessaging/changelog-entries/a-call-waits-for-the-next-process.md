- **A call no longer fails when it meets another endpoint in the middle of a restart.** A tuery or typermedia tommand from one
  endpoint to another already waited, within the handler-availability timeout, when no endpoint that handles it was connected.
  It now waits for the endpoint's next process in these two cases too, and is then sent again. In both it certainly wasn't
  executed:
  - **The other endpoint rejected the call because it was stopping.** Until now, the call failed at once, with an
    `EndpointStoppingBeforeExecutionException`.
  - **The other endpoint's process was gone, and the calling endpoint hadn't noticed yet,** such as in the first second after
    a crash. Until now, the call failed at once, with a `TessageNotExecutedException`.
- **What this changes for code that calls another endpoint:**
  - A call to an endpoint that stops or crashes for good fails only when the handler-availability timeout expires, 30 seconds
    unless declared otherwise, with a `NoHandlerForTypermediaTypeException`. That was already so for a call made a second later.
  - Code that catches `EndpointStoppingBeforeExecutionException` to make the call again is no longer needed where one endpoint
    calls another. Such a call gets it only when its own endpoint is stopping too.
  - `TypermediaClient` is unchanged. It connects to the addresses it is given, and waits for nothing.
  - A call that is cut off after it was sent still fails with a `TessageOutcomeUnknownException`, and is never sent again.
- **Fixed: a handler that waited for another endpoint held up its own endpoint's stop,** for up to the handler-availability
  timeout. A tuery handler or a typermedia tommand handler that sent something no known or connected endpoint handles went on
  waiting for one while its endpoint stopped, and the stop waited for the handler. Now such a call or send fails at once when
  the stop begins, as the documentation says: with a `NoHandlerForTypermediaTypeException` or
  `MultipleHandlersForTypermediaTypeException`, and an exactly-once tommand with a `NoHandlerForTessageTypeException`. So a
  handler that runs while its endpoint stops no longer finds an endpoint that connects only then. One that is connected already,
  it can still call. `IEndpoint.AwaitReadinessAsync` also throws as soon as the stop begins.
