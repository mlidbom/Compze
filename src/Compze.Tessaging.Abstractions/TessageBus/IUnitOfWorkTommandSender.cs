
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Sends exactly-once tommands within the caller's unit of work: the send joins the caller's ambient transaction, so a<br/>
/// rolled-back unit of work never leaks a tommand. Code outside any unit of work sends through<br/>
/// <see cref="IIndependentTommandSender"/>, the independent counterpart that gives each send its own.</summary>
public interface IUnitOfWorkTommandSender
{
   ///<summary>Sends <paramref name="tommand"/> within the caller's unit of work, exactly-once. A tommand whose handler is in<br/>
   /// this endpoint's own roster executes inline in the caller's execution (the consistency law), unless the handler is<br/>
   /// deferred: then the endpoint's own inbox stores it inside the caller's transaction, and handles it in a unit of work of<br/>
   /// its own once the caller has committed. Any other joins the ambient transaction through the endpoint's outbox — a durable<br/>
   /// row written inside the caller's transaction, which is why the send is async: exactly-once kinds are async end to end —<br/>
   /// and its receiver executes its handler in a unit of work of its own.</summary>
   ///<param name="tommand">The tommand to send.</param>
   ///<param name="cancellationToken">The inline handler, the wait for a receiver, and the outbox write or deferred inbox admission honour<br/>
   /// this token. Cancellation during persistence throws an <see cref="OperationCanceledException"/> and rolls back the sender's<br/>
   /// unit of work. Once the send returns, delivery follows the outcome of that unit of work independently of this token.</param>
   Task SendAsync(IExactlyOnceTommand tommand, CancellationToken cancellationToken = default);
}
