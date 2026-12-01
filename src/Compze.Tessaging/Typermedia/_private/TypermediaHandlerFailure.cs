namespace Compze.Tessaging.Typermedia._private;

///<summary>Raised only around the invocation of an application handler. An exception from subsequently committing or<br/>
/// disposing its scope takes its own path and cannot be certified as a handler failure.</summary>
sealed class TypermediaHandlerFailure(Exception cause) : Exception(cause.Message, cause);
