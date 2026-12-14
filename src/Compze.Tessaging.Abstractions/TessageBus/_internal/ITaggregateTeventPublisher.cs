using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._internal;

///<summary>Publishes a taggregate's tevent within the caller's unit of work, for the taggregate store that keeps the taggregate: the<br/>
/// very publication <see cref="IUnitOfWorkTeventPublisher.Publish"/> makes of any other tevent, by the same publisher, in the same<br/>
/// transaction, through the same delivery legs, such as the endpoint's outbox.</summary>
///<remarks>It exists because <see cref="IUnitOfWorkTeventPublisher"/> and <see cref="IIndependentTeventPublisher"/> refuse a taggregate's<br/>
/// tevent: published from outside its taggregate, it changes no taggregate, and tells subscribers of a change that never happened.<br/>
/// Only Compze.Teventive's taggregate stores publish through this, each tevent as its taggregate published it.</remarks>
interface ITaggregateTeventPublisher
{
   ///<summary>Publishes <paramref name="taggregateTevent"/> on the calling thread, as <see cref="IUnitOfWorkTeventPublisher.Publish"/><br/>
   /// publishes any other tevent: its participation handlers registered in their synchronous form, then, for an<br/>
   /// <see cref="IExactlyOnceTevent"/>, the durable outbox rows its contract demands, written in the caller's transaction as it commits.</summary>
   void Publish(ITevent taggregateTevent);
}
