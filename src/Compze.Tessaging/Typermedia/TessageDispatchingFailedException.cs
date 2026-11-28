namespace Compze.Tessaging.Typermedia;

///<summary>Thrown to the sender of a typermedia tessage that could not be executed: its handler threw, in the endpoint that<br/>
/// serves it, which may be the sender's own, or the transport could not deliver it. The message says which, and holds a<br/>
/// handler's exception as text.</summary>
public class TessageDispatchingFailedException(string details) : Exception($"""
                                                                           Dispatching tessage failed:
                                                                           {details}
                                                                           """)
{
   //refactor: The handler's exception crosses only as its text, so a caller can't tell one failure from another by type,
   //   and the remote stack trace is only part of a message. (website-and-docs, 2026-11-24)
}
