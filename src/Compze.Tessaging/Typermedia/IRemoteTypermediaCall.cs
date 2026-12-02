namespace Compze.Tessaging.Typermedia;

///<summary>The call currently being handled in this scope or unit of work. Each receiver-side try sees the same<br/>
/// deadline and token, including when a navigator serves the call through loopback.</summary>
public interface IRemoteTypermediaCall
{
   RemoteCallDeadline Deadline { get; }
   CancellationToken CancellationToken { get; }
}
