using Compze.Tessaging.Validation._internal;
using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Routing;
using JetBrains.Annotations;
using Compze.UnitOfWork;
using Compze.Internals.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private;

static class UnitOfWorkTeventPublisherRegistrar
{
   public static IComponentRegistrar UnitOfWorkTeventPublisher(this IComponentRegistrar registrar)
      => registrar.Register(_private.UnitOfWorkTeventPublisher.RegisterWith);
}

///<summary>The <see cref="IUnitOfWorkTeventPublisher"/>: routes each published tevent by the delivery contract its type declares.<br/>
/// Participation — synchronous delivery to this process's handlers through the engine's one executor<br/>
/// (<see cref="TessageHandlerExecutor"/>), within the caller's transaction — is the leg every tevent travels; an<br/>
/// <see cref="IExactlyOnceTevent"/> additionally travels the endpoint's<br/>
/// <see cref="IExactlyOnceTeventDeliveryLeg"/>, and a remotable tevent whose type declares no exactly-once guarantee the endpoint's<br/>
/// <see cref="IBestEffortTeventDeliveryLeg"/>, when the composition wires them. Zero wired legs is the deliberately in-process<br/>
/// composition, where participation already serves every subscriber that can exist; a remote-capable endpoint missing the leg a<br/>
/// tevent's contract demands is a loud publish error — never a silent downgrade.</summary>
///<remarks>As <see cref="IUnitOfWorkTeventPublisher"/> it refuses a taggregate's tevent (<see cref="PublishingFromOutsideATaggregate"/>), and as<br/>
/// <see cref="ITaggregateTeventPublisher"/> it publishes one for the taggregate store that keeps its taggregate: the same publication.</remarks>
[UsedImplicitly] partial class UnitOfWorkTeventPublisher : IUnitOfWorkTeventPublisher, ITaggregateTeventPublisher
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Scoped.For<IUnitOfWorkTeventPublisher, ITaggregateTeventPublisher>()
                                  .CreatedBy((TessageHandlerExecutor executor, AdmissionOfUnitsOfWork admission, TeventObservationDispatcher observationDispatcher, IComponentSet<IExactlyOnceTeventDeliveryLeg> exactlyOnceDeliveryLegs, IComponentSet<IBestEffortTeventDeliveryLeg> bestEffortDeliveryLegs, TeventTypeClosures teventTypeClosures, IScopeResolver scopeResolver)
                                                => new UnitOfWorkTeventPublisher(executor, admission, observationDispatcher, exactlyOnceDeliveryLegs, bestEffortDeliveryLegs, teventTypeClosures, scopeResolver)))
                  .Register(TeventTypeClosures.RegisterWith);

   readonly TessageHandlerExecutor _executor;
   readonly AdmissionOfUnitsOfWork _admission;
   readonly TeventObservationDispatcher _observationDispatcher;
   readonly IExactlyOnceTeventDeliveryLeg? _exactlyOnceDeliveryLeg;
   readonly IBestEffortTeventDeliveryLeg? _bestEffortDeliveryLeg;
   readonly TeventTypeClosures _teventTypeClosures;
   readonly IScopeResolver _scopeResolver;

   UnitOfWorkTeventPublisher(TessageHandlerExecutor executor, AdmissionOfUnitsOfWork admission, TeventObservationDispatcher observationDispatcher, IEnumerable<IExactlyOnceTeventDeliveryLeg> exactlyOnceDeliveryLegs, IEnumerable<IBestEffortTeventDeliveryLeg> bestEffortDeliveryLegs, TeventTypeClosures teventTypeClosures, IScopeResolver scopeResolver)
   {
      _executor = executor;
      _admission = admission;
      _observationDispatcher = observationDispatcher;
      _exactlyOnceDeliveryLeg = exactlyOnceDeliveryLegs.SingleOrDefault();
      _bestEffortDeliveryLeg = bestEffortDeliveryLegs.SingleOrDefault();
      _teventTypeClosures = teventTypeClosures;
      _scopeResolver = scopeResolver;
   }

   public void Publish(ITevent tevent)
   {
      PublishingFromOutsideATaggregate.AssertIsNotATaggregatesTevent(tevent);
      PublishOnTheCallingThread(tevent);
   }

   void ITaggregateTeventPublisher.Publish(ITevent taggregateTevent) => PublishOnTheCallingThread(taggregateTevent);

   void PublishOnTheCallingThread(ITevent tevent)
   {
      var wrappedTevent = PublisherTevent.Wrapped(tevent); //Routing operates on the publisher-identifying wrapper's type.
      var unitOfWork = UnitOfWorkToPublishWithin(wrappedTevent);
      var remoteDelivery = RemoteDeliveryFor(wrappedTevent);
      QueueForTheObserversAtTheCommitOf(unitOfWork, wrappedTevent);
      _executor.ExecuteTeventHandlers(wrappedTevent, unitOfWork, SynchronousCall.Publish);
      remoteDelivery?.Deliver();
   }

   public async Task PublishAsync(ITevent tevent, CancellationToken cancellationToken = default)
   {
      PublishingFromOutsideATaggregate.AssertIsNotATaggregatesTevent(tevent);
      var wrappedTevent = PublisherTevent.Wrapped(tevent); //Routing operates on the publisher-identifying wrapper's type.
      var unitOfWork = UnitOfWorkToPublishWithin(wrappedTevent);
      var remoteDelivery = RemoteDeliveryFor(wrappedTevent);
      QueueForTheObserversAtTheCommitOf(unitOfWork, wrappedTevent);
      await _executor.ExecuteTeventHandlersAsync(wrappedTevent, unitOfWork, cancellationToken).caf();
      if(remoteDelivery != null) await remoteDelivery.DeliverAsync(cancellationToken).caf();
   }

   ///<summary>The caller's unit of work, which <paramref name="wrappedTevent"/> is published within: asserted to exist, and admitted by<br/>
   /// the engine's <see cref="AdmissionOfUnitsOfWork"/>, which refuses it once the engine's stop has begun.</summary>
   IUnitOfWorkResolver UnitOfWorkToPublishWithin(IPublisherTevent<ITevent> wrappedTevent)
   {
      State.Assert(Transaction.Current != null,
                   () => $"{nameof(IUnitOfWorkTeventPublisher)} publishes within the caller's unit of work, and there is no ambient transaction — no unit of work to publish within. Run the caller through ExecuteUnitOfWork, or publish through {nameof(IIndependentTeventPublisher)}, which runs each publish as its own unit of work.");
      var unitOfWork = IUnitOfWorkResolver.InTheAmbientTransaction(_scopeResolver);
      _admission.Admit(unitOfWork, wrappedTevent.Tevent);
      return unitOfWork;
   }

   ///<summary>Observation observes committed facts only: the tevent is queued for its observers, with the rest of this unit of work's<br/>
   /// tevents, when it commits — a rolled-back publish is never observed — and dispatched off-thread. It is collected before<br/>
   /// participation runs, so a tevent a participation handler publishes in response comes after this one: observers see cause<br/>
   /// before consequence.</summary>
   void QueueForTheObserversAtTheCommitOf(IUnitOfWorkResolver unitOfWork, IPublisherTevent<ITevent> wrappedTevent)
   {
      TessageInspector.AssertValidToExecuteLocally(wrappedTevent);
      _observationDispatcher.QueueAtTheCommitOf(unitOfWork, wrappedTevent);
   }

   ///<summary>The remote delivery the tevent's declared contract selects — resolved and validated before participation dispatches,<br/>
   /// so an invalid or unroutable publish fails before any handler runs. Null when the tevent travels by participation alone:<br/>
   /// its type declares no remotability, or the endpoint wires no remote delivery at all.</summary>
   RemoteDelivery? RemoteDeliveryFor(IPublisherTevent<ITevent> wrappedTevent)
   {
      switch(wrappedTevent)
      {
         case IPublisherTevent<IExactlyOnceTevent> exactlyOnceTevent:
            if(_exactlyOnceDeliveryLeg is not {} exactlyOnceDeliveryLeg)
               return NoRemoteDeliveryOnThisDeliberatelyInProcessEndpoint(exactlyOnceTevent.Tevent, unwiredLeg: "the exactly-once delivery leg (the outbox, wired by exactly-once Tessaging on a database-backed foundation)");
            AssertValidToPublishToOtherEndpoints(exactlyOnceTevent);
            return new RemoteDelivery.ExactlyOnce(exactlyOnceDeliveryLeg, exactlyOnceTevent);
         case IPublisherTevent<IRemotableTevent> bestEffortTevent:
            if(_bestEffortDeliveryLeg is not {} bestEffortDeliveryLeg)
               return NoRemoteDeliveryOnThisDeliberatelyInProcessEndpoint(bestEffortTevent.Tevent, unwiredLeg: "the best-effort delivery leg (wired by distributed and exactly-once Tessaging alike)");
            AssertValidToPublishToOtherEndpoints(bestEffortTevent);
            return new RemoteDelivery.BestEffort(bestEffortDeliveryLeg, bestEffortTevent);
         default:
            return null; //The tevent's type declares no remotability: participation is all the delivery there is.
      }
   }

   ///<summary>Asserts that the tevent may travel to other endpoints: that it is valid to send remote, and that this endpoint<br/>
   /// maps its whole type-closure, so that it resolves every subscription the tevent matches (<see cref="TeventTypeClosures"/>).</summary>
   void AssertValidToPublishToOtherEndpoints(IPublisherTevent<IRemotableTevent> wrappedTevent)
   {
      TessageInspector.AssertValidToSendRemote(wrappedTevent.Tevent);
      _teventTypeClosures.AssertThisEndpointMapsTheTypeClosureOf(wrappedTevent.GetType());
   }

   ///<summary>Zero wired legs is the deliberately in-process composition — no subscriber outside this process can exist, so<br/>
   /// participation already delivers the tevent's full guarantee and the missing leg is vacuous. On an endpoint that wires ANY<br/>
   /// remote delivery, subscribers may be remote, so a tevent whose contract demands a leg the endpoint did not wire is a loud<br/>
   /// publish error: silently degrading a delivery guarantee is data loss dressed as success.</summary>
   RemoteDelivery? NoRemoteDeliveryOnThisDeliberatelyInProcessEndpoint(ITevent tevent, string unwiredLeg)
   {
      State.Assert(_exactlyOnceDeliveryLeg == null && _bestEffortDeliveryLeg == null,
                   $"Publishing {tevent.GetType().FullName} demands {unwiredLeg}, which this endpoint does not wire — even though it wires other remote tevent delivery, so its subscribers may be remote. A tevent whose contract needs a delivery leg the endpoint did not wire is a publish error, never a silent downgrade: wire the missing leg, or publish a tevent whose type does not demand it.");
      return null;
   }
}
