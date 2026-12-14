
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Publishes tevents within the caller's unit of work: the publisher is scoped, participation delivers through the<br/>
/// caller's scope, and the caller's ambient transaction decides when remote delivery happens. Anything running inside a unit of<br/>
/// work can publish through it, while code outside any unit of work publishes through <see cref="IIndependentTeventPublisher"/>, the independent counterpart<br/>
/// that gives each publish its own. The publisher routes each tevent by the delivery contract its type declares<br/>
/// (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>):<br/>
/// every tevent is delivered to this process's subscribed handlers within the caller's transaction — the participation rung,<br/>
/// the strongest delivery there is — and queued for this process's observers when that transaction commits (observation,<br/>
/// outside every transaction);<br/>
/// an <see cref="IExactlyOnceTevent"/> additionally travels the durable delivery leg to its remote subscribers — through the<br/>
/// endpoint's outbox, on commit — and a remotable tevent whose type declares no exactly-once guarantee the best-effort leg —<br/>
/// best-effort, on commit — when the endpoint's composition wires them. An endpoint that wires no remote delivery is a<br/>
/// deliberately in-process composition: every subscriber is local and already served by participation.</summary>
///<remarks>The ambient transaction is required and honored: publishing with none present throws — there is no unit of work to<br/>
/// publish within, and <see cref="IIndependentTeventPublisher"/> is the interface for such callers. Remote delivery happens only on<br/>
/// commit, so a rolled-back transaction never leaks a tevent — and participation's handlers run inside that same<br/>
/// transaction, so their effects roll back with it. A tevent published without a publisher-identifying wrapper<br/>
/// (<see cref="IPublisherTevent{TTevent}"/>) is wrapped before routing.</remarks>
///<remarks>Both forms publish every tevent kind, the same way: <see cref="Publish"/> on the calling thread, for a caller that is<br/>
/// synchronous, such as a taggregate, and <see cref="PublishAsync"/> holding no thread while it awaits. They differ in the<br/>
/// participation handlers they run: <see cref="Publish"/> runs only handlers registered in their synchronous form, since waiting<br/>
/// for an asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. An<br/>
/// <see cref="IExactlyOnceTevent"/>'s outbox rows are written within the caller's transaction by either: by synchronous commands<br/>
/// from <see cref="Publish"/>.</remarks>
///<remarks>Neither publishes a taggregate's tevent, wrapped in its wrapper tevent or not: each throws an <see cref="ArgumentException"/>.<br/>
/// Only the taggregate publishes its tevents. Published from anywhere else, a taggregate's tevent changes no taggregate, and tells<br/>
/// subscribers of a change that never happened.</remarks>
//todo: The second remarks' last sentence lost its end when 0.53.0 moved the outbox's writes to the commit: "An IExactlyOnceTevent's
//   outbox rows are written within the caller's transaction by either: by synchronous commands from Publish." It should say that
//   either form leaves them to be written just before the caller's unit of work commits. Left for the package's next release.
public interface IUnitOfWorkTeventPublisher
{
   ///<summary>Publishes <paramref name="tevent"/> per the delivery contract its type declares, on the calling thread: its participation<br/>
   /// handlers, then, for an <see cref="IExactlyOnceTevent"/>, the durable outbox rows its contract demands, which are written as the<br/>
   /// caller's unit of work commits.</summary>
   ///<remarks>It runs only participation handlers registered in their synchronous form: when any handler the tevent would run was<br/>
   /// registered in its asynchronous form, it throws an <see cref="InvalidOperationException"/> before any handler runs. Publish such<br/>
   /// a tevent with <see cref="PublishAsync"/>, or register the handler in its synchronous form. A taggregate's tevents are published<br/>
   /// the same way, synchronously, as the taggregate publishes them, so a participation handler of a taggregate's tevents is<br/>
   /// registered in its synchronous form.</remarks>
   ///<exception cref="ArgumentException"><paramref name="tevent"/> is a taggregate's tevent, or wraps one: only its taggregate<br/>
   /// publishes it.</exception>
   void Publish(ITevent tevent);

   ///<summary>Schedules a plain <see cref="IExactlyOnceTevent"/> in this exactly-once endpoint's inbox, in the caller's
   /// unit of work. Once <paramref name="earliestHandlingTime"/> is due by the publisher's clock, the <see cref="TimeProvider"/> in its container, a new unit of
   /// work publishes it to the subscribers then known. A stopped publisher publishes after it restarts.</summary>
   void PublishAt(IExactlyOnceTevent tevent, DateTimeOffset earliestHandlingTime);

   ///<summary>Schedules as <see cref="PublishAt"/> does. The schedule's row is written as the caller's unit of work commits, which makes<br/>
   /// the schedule durable. Cancelled before it returns, <paramref name="cancellationToken"/> makes it throw an<br/>
   /// <see cref="OperationCanceledException"/>, and the caller's unit of work rolls back.</summary>
   Task PublishAtAsync(IExactlyOnceTevent tevent, DateTimeOffset earliestHandlingTime, CancellationToken cancellationToken = default);

   ///<summary>Publishes <paramref name="tevent"/> per the delivery contract its type declares, awaiting participation. It runs<br/>
   /// participation handlers of either form. An <see cref="IExactlyOnceTevent"/>'s durable outbox rows, which its contract demands, are<br/>
   /// written as the caller's unit of work commits.</summary>
   ///<remarks>Writing them as the unit of work commits, rather than as the tevent is published, keeps a unit of work that publishes<br/>
   /// and then goes on working from holding up the other units of work that publish to the same subscribers: each subscriber gets<br/>
   /// the tevents in the order their units of work committed. A database failure to write them fails the unit of work's commit.</remarks>
   ///<param name="tevent">The tevent to publish.</param>
   ///<param name="cancellationToken">The participating handlers honour this token. Cancelled before the publish returns, it throws an<br/>
   /// <see cref="OperationCanceledException"/>, and the publisher's unit of work rolls back. Once the publish returns, delivery follows<br/>
   /// the outcome of that unit of work independently of this token.</param>
   ///<exception cref="ArgumentException"><paramref name="tevent"/> is a taggregate's tevent, or wraps one: only its taggregate<br/>
   /// publishes it.</exception>
   Task PublishAsync(ITevent tevent, CancellationToken cancellationToken = default);
}
