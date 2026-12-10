
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus;

///<summary>Publishes tevents from code that runs outside any unit of work — application code with no ambient scope or<br/>
/// transaction, such as host-level infrastructure or a service narrating analytics facts. Each publish runs as its own<br/>
/// independent unit of work: a fresh scope paired with its own transaction, committed when the call returns. The independent<br/>
/// counterpart of <see cref="IUnitOfWorkTeventPublisher"/>, which publishes within the caller's unit of work.</summary>
///<remarks>Why it exists: <see cref="IUnitOfWorkTeventPublisher"/> is scoped — participation delivers to handlers through the<br/>
/// caller's scope — so code outside any scope cannot resolve it. Without this interface such code must hand-build a unit of work out<br/>
/// of container primitives to say one domain verb. This publisher is a singleton, resolvable from the root, so a plain<br/>
/// application class takes it as an ordinary constructor dependency and publishes with one call.</remarks>
///<remarks>Independence is asserted, not assumed: publishing from within an ambient transaction throws, because the publish<br/>
/// would silently join that transaction instead of standing alone. Inside a unit of work, publish through<br/>
/// <see cref="IUnitOfWorkTeventPublisher"/>, which deliberately joins it.</remarks>
///<remarks>Neither publishes a taggregate's tevent, wrapped in its wrapper tevent or not: each throws an <see cref="ArgumentException"/>,<br/>
/// as <see cref="IUnitOfWorkTeventPublisher"/> does. Only the taggregate publishes its tevents.</remarks>
public interface IIndependentTeventPublisher
{
   ///<summary>Publishes <paramref name="tevent"/> as its own unit of work, routed per the delivery contract its type declares, on the<br/>
   /// calling thread, as <see cref="IUnitOfWorkTeventPublisher.Publish"/> does within the caller's. The unit of work commits when the<br/>
   /// call returns: this process's subscribed handlers have run, a best-effort remotable tevent has been handed to the wire, and an<br/>
   /// exactly-once tevent is durably on its way.</summary>
   ///<remarks>It runs only participation handlers registered in their synchronous form, as<br/>
   /// <see cref="IUnitOfWorkTeventPublisher.Publish"/> does.</remarks>
   ///<exception cref="ArgumentException"><paramref name="tevent"/> is a taggregate's tevent, or wraps one: only its taggregate<br/>
   /// publishes it.</exception>
   void Publish(ITevent tevent);

   ///<summary>Publishes <paramref name="tevent"/> as its own unit of work, awaiting participation and the durable outbox write an<br/>
   /// <see cref="IExactlyOnceTevent"/>'s contract demands. It runs participation handlers of either form. The unit of work<br/>
   /// commits when the awaited publish completes; an exactly-once tevent is then durably on its way.</summary>
   ///<param name="tevent">The tevent to publish.</param>
   ///<param name="cancellationToken">Gives up the publish, as for <see cref="IUnitOfWorkTeventPublisher.PublishAsync"/>: the<br/>
   /// unit of work then rolls back.</param>
   ///<exception cref="ArgumentException"><paramref name="tevent"/> is a taggregate's tevent, or wraps one: only its taggregate<br/>
   /// publishes it.</exception>
   Task PublishAsync(ITevent tevent, CancellationToken cancellationToken = default);
}
