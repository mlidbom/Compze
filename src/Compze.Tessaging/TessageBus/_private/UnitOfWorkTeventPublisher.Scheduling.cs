using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

partial class UnitOfWorkTeventPublisher
{
   public void PublishAt(IExactlyOnceTevent tevent, DateTimeOffset earliestHandlingTime)
   {
      var scope = UnitOfWorkToScheduleIn(tevent);
      scope.Resolve<IInbox>().AdmitTommandSentToItself(ScheduledTeventPublication.Of(tevent, earliestHandlingTime.UtcDateTime, scope));
   }

   public Task PublishAtAsync(IExactlyOnceTevent tevent, DateTimeOffset earliestHandlingTime, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var scope = UnitOfWorkToScheduleIn(tevent);
      return scope.Resolve<IInbox>().AdmitTommandSentToItselfAsync(ScheduledTeventPublication.Of(tevent, earliestHandlingTime.UtcDateTime, scope), cancellationToken);
   }

   IUnitOfWorkResolver UnitOfWorkToScheduleIn(IExactlyOnceTevent tevent)
   {
      Argument.NotNull(tevent);
      Argument.Assert(tevent is not IPublisherTevent<ITevent>, () => "Schedule the bare exactly-once tevent. It is wrapped when published.");
      Argument.Assert(!tevent.RequiresImmediatePublication,
                      () => "A taggregate tevent records a change at the version it gave the taggregate. Schedule a plain exactly-once tevent instead.");
      State.Assert(_exactlyOnceDeliveryLeg != null, () => "Scheduling a tevent requires an exactly-once endpoint with a durable inbox.");
      var wrapped = PublisherTevent.WrapTevent(tevent);
      var unitOfWork = UnitOfWorkToPublishWithin(wrapped);
      AssertValidToPublishToOtherEndpoints(wrapped);
      return unitOfWork;
   }
}
