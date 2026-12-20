
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Sends exactly-once tommands within the caller's unit of work: the send joins the caller's ambient transaction, so a<br/>
/// rolled-back unit of work never leaks a tommand. Code outside any unit of work sends through<br/>
/// <see cref="IIndependentTommandSender"/>, the independent counterpart that gives each send its own.</summary>
///<remarks>Both forms send every exactly-once tommand, the same way: <see cref="Send"/> on the calling thread, for a caller that is<br/>
/// synchronous, such as a participation handler of a taggregate's tevents, and <see cref="SendAsync"/> blocking no thread while it<br/>
/// awaits. They differ in the inline handler they run: <see cref="Send"/> runs only one registered in its synchronous form.</remarks>
///<remarks>An <see cref="IAtLeastOnceTommand"/> with a nontransactional handler is always admitted
/// durably, including on the sending endpoint itself. Its method can repeat after interruption. Its returned
/// tessages commit together with completion of the original tommand.</remarks>
public interface IUnitOfWorkTommandSender
{
   ///<summary>Sends <paramref name="tommand"/> within the caller's unit of work, exactly-once, as <see cref="SendAsync"/> does, on the<br/>
   /// calling thread: a durable row written by synchronous commands inside the caller's transaction, through the endpoint's outbox,<br/>
   /// or its own inbox when the handler is deferred.</summary>
   ///<remarks>A tommand whose handler is in this endpoint's own handler map, and not deferred, executes inline, and its handler must have<br/>
   /// been registered in its synchronous form: one registered in its asynchronous form makes this throw an<br/>
   /// <see cref="InvalidOperationException"/> before it runs, since waiting for it needs a free thread-pool thread, and stalls while the<br/>
   /// pool is busy. When no endpoint that handles the tommand is bindable, it waits on the calling thread, at most the endpoint's<br/>
   /// handler-availability timeout, and fails as <see cref="SendAsync"/> does when that runs out.</remarks>
   ///<param name="tommand">The tommand to send.</param>
   ///<param name="cancellationToken">Gives up the send while it waits for a receiver: it then throws an<br/>
   /// <see cref="OperationCanceledException"/>, and the sender's unit of work rolls back.</param>
   void Send(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default);

   ///<summary>Sends <paramref name="tommand"/> within the caller's unit of work under its declared handling contract. A tommand whose handler is in<br/>
   /// this endpoint's own handler map executes inline in the caller's execution (the consistency law), unless the handler is<br/>
   /// deferred: then the endpoint's own inbox stores it inside the caller's transaction, as it commits, and handles it in a unit of work of<br/>
   /// its own once the caller has committed. Any other joins the ambient transaction through the endpoint's outbox — a durable<br/>
   /// row written inside the caller's transaction, as it commits — and its receiver executes its handler in a unit of work of its own.</summary>
   ///<remarks>The outbox or inbox row is written as the caller's unit of work commits, rather than as the tommand is sent, so that a<br/>
   /// unit of work that sends and then goes on working doesn't block the other units of work that send to the same receiver: the<br/>
   /// receiver gets the tommands in the order their units of work committed. A database failure to write it fails the unit of work's<br/>
   /// commit.</remarks>
   ///<param name="tommand">The tommand to send.</param>
   ///<param name="cancellationToken">The inline handler and the wait for a receiver honour this token.<br/>
   /// Cancelled before the send returns, it throws an <see cref="OperationCanceledException"/>, and the sender's unit of work rolls<br/>
   /// back. Once the send returns, delivery follows the outcome of that unit of work independently of this token.</param>
   Task SendAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default);
}
