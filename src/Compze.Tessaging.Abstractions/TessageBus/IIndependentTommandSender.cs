
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Sends exactly-once tommands from code that runs outside any unit of work — application code with no ambient scope<br/>
/// or transaction. Each send runs as its own independent unit of work, committed when the call returns: the tommand is then<br/>
/// durably in the endpoint's outbox and on its way. The independent counterpart of <see cref="IUnitOfWorkTommandSender"/>,<br/>
/// which sends within the caller's unit of work.</summary>
///<remarks>An <see cref="IExactlyOnceTommand"/> must be sent transactionally — the outbox row and the sender's other effects<br/>
/// commit atomically — so a caller without a unit of work needs one begun for it; that is exactly what this sender does.<br/>
/// Independence is asserted, not assumed: sending from within an ambient transaction throws, because the send would silently<br/>
/// join that transaction instead of standing alone. Inside a unit of work, send through<br/>
/// <see cref="IUnitOfWorkTommandSender"/>, which deliberately joins it. Resolvable from the root: a singleton, so plain<br/>
/// application classes take it as an ordinary constructor dependency.</remarks>
///<remarks>An <see cref="IAtLeastOnceTommand"/> with a nontransactional handler is always admitted
/// durably, including on the sending endpoint itself. Its method can repeat after interruption. Its returned
/// tessages commit together with completion of the original tommand.</remarks>
public interface IIndependentTommandSender
{
   ///<summary>Sends <paramref name="tommand"/> as its own unit of work, on the calling thread — see <see cref="IUnitOfWorkTommandSender.Send"/>.<br/>
   /// The unit of work commits when the send returns; the tommand is then durably on its way under its declared handling contract.</summary>
   ///<param name="tommand">The tommand to send.</param>
   ///<param name="cancellationToken">Gives up the send, as for <see cref="IUnitOfWorkTommandSender.Send"/>: the unit of work then<br/>
   /// rolls back.</param>
   void Send(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default);

   ///<summary>Sends <paramref name="tommand"/> as its own unit of work — see <see cref="IUnitOfWorkTommandSender.SendAsync"/>.<br/>
   /// The unit of work commits when the awaited send completes; the tommand is then durably on its way under its declared handling contract.</summary>
   ///<param name="tommand">The tommand to send.</param>
   ///<param name="cancellationToken">Gives up the send, as for <see cref="IUnitOfWorkTommandSender.SendAsync"/>: the unit of<br/>
   /// work then rolls back.</param>
   Task SendAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default);
}
