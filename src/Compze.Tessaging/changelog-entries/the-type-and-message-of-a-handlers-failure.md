- **Upgrade all of an application's processes together: this version changes what they send each other.** The transport's
  protocol is at version 7, so a process with this version and one with 0.110.0-alpha or earlier can't call each other. A
  call between them fails with a `TessageNotExecutedException` whose `InnerException` is a
  `ProtocolVersionMismatchException`. A pipe's name now begins `Compze.v7.`. What is stored is unchanged.
- **`TessageHandlerFailedException` gives the type and the message of the exception that failed the call.** Both used to
  exist only inside the exception's own long message, so an application couldn't show the handler's message alone. The
  long message is unchanged.
  - **`OriginalExceptionMessage`** is the message of the exception that the handler threw.
  - **`OriginalExceptionType`** is the full .NET name of that exception's type, for showing and logging only. Code that
    makes decisions by it breaks when the exception is renamed.
  - If the handler returned a result that can't be serialized, they give the message and the type of the exception that
    the serialization failed with.
