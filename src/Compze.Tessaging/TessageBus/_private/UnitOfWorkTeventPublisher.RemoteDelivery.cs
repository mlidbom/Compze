using System.Diagnostics;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

partial class UnitOfWorkTeventPublisher
{
   ///<summary>The remote delivery a published tevent's declared contract selects, run after participation: by the synchronous<br/>
   /// <see cref="Publish"/> on the calling thread, or by <see cref="PublishAsync"/>.</summary>
   abstract class RemoteDelivery
   {
      internal abstract void Deliver();
      internal abstract Task DeliverAsync(CancellationToken cancellationToken);

      ///<summary>An <see cref="IExactlyOnceTevent"/>'s: the outbox's rows, written inside the caller's transaction.</summary>
      internal sealed class ExactlyOnce : RemoteDelivery
      {
         readonly IExactlyOnceTeventDeliveryLeg _leg;
         readonly IPublisherTevent<IExactlyOnceTevent> _wrappedTevent;

         internal ExactlyOnce(IExactlyOnceTeventDeliveryLeg leg, IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
         {
            _leg = leg;
            _wrappedTevent = wrappedTevent;
         }

         //wip: the outbox's synchronous write comes with increment 6 of
         //   src/Compze.Tessaging/dev_docs/WIP/synchronous-calls-run-only-synchronous-handlers.md, until which Publish refuses an
         //   exactly-once tevent before choosing its delivery.
         internal override void Deliver() => throw new UnreachableException("Publish refuses an exactly-once tevent before choosing its delivery.");

         internal override Task DeliverAsync(CancellationToken cancellationToken) => _leg.PublishTransactionallyAsync(_wrappedTevent, cancellationToken);
      }

      ///<summary>A remotable tevent's whose type declares no exactly-once guarantee: handed to the best-effort leg, which sends it on<br/>
      /// commit.</summary>
      internal sealed class BestEffort : RemoteDelivery
      {
         readonly IBestEffortTeventDeliveryLeg _leg;
         readonly IPublisherTevent<IRemotableTevent> _wrappedTevent;

         internal BestEffort(IBestEffortTeventDeliveryLeg leg, IPublisherTevent<IRemotableTevent> wrappedTevent)
         {
            _leg = leg;
            _wrappedTevent = wrappedTevent;
         }

         internal override void Deliver() => _leg.PublishBestEffort(_wrappedTevent);

         internal override Task DeliverAsync(CancellationToken cancellationToken)
         {
            Deliver();
            return Task.CompletedTask;
         }
      }
   }
}
