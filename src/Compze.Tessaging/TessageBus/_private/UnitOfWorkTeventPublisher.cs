using Compze.Tessaging.Validation._internal;
using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Routing;
using JetBrains.Annotations;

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
[UsedImplicitly] class UnitOfWorkTeventPublisher : IUnitOfWorkTeventPublisher
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Scoped.For<IUnitOfWorkTeventPublisher>()
                                  .CreatedBy((TessageHandlerExecutor executor, TeventObservationDispatcher observationDispatcher, IComponentSet<IExactlyOnceTeventDeliveryLeg> exactlyOnceDeliveryLegs, IComponentSet<IBestEffortTeventDeliveryLeg> bestEffortDeliveryLegs, TeventTypeClosures teventTypeClosures, IScopeResolver scopeResolver)
                                                => new UnitOfWorkTeventPublisher(executor, observationDispatcher, exactlyOnceDeliveryLegs, bestEffortDeliveryLegs, teventTypeClosures, scopeResolver)))
                  .Register(TeventTypeClosures.RegisterWith);

   readonly TessageHandlerExecutor _executor;
   readonly TeventObservationDispatcher _observationDispatcher;
   readonly IExactlyOnceTeventDeliveryLeg? _exactlyOnceDeliveryLeg;
   readonly IBestEffortTeventDeliveryLeg? _bestEffortDeliveryLeg;
   readonly TeventTypeClosures _teventTypeClosures;
   readonly IScopeResolver _scopeResolver;

   UnitOfWorkTeventPublisher(TessageHandlerExecutor executor, TeventObservationDispatcher observationDispatcher, IEnumerable<IExactlyOnceTeventDeliveryLeg> exactlyOnceDeliveryLegs, IEnumerable<IBestEffortTeventDeliveryLeg> bestEffortDeliveryLegs, TeventTypeClosures teventTypeClosures, IScopeResolver scopeResolver)
   {
      _executor = executor;
      _observationDispatcher = observationDispatcher;
      _exactlyOnceDeliveryLeg = exactlyOnceDeliveryLegs.SingleOrDefault();
      _bestEffortDeliveryLeg = bestEffortDeliveryLegs.SingleOrDefault();
      _teventTypeClosures = teventTypeClosures;
      _scopeResolver = scopeResolver;
   }

   public void Publish(ITevent tevent)
   {
      var wrappedTevent = PublisherTevent.Wrapped(tevent);
      //Synchrony follows the type: an exactly-once publish writes durable rows inside the caller's transaction - database I/O,
      //async end to end by the type's contract - so the synchronous Publish refuses it. (C# cannot exclude a subtype statically,
      //so the type contract is enforced here, exactly as the handler declaration verbs enforce theirs.) With the exactly-once
      //kind excluded, the bridge below bridges only participation - the handlers of the kinds whose contract keeps sync first-class.
      State.Assert(wrappedTevent is not IPublisherTevent<IExactlyOnceTevent>,
                   () => $"{tevent.GetType().FullName} declares the exactly-once contract, and exactly-once kinds are async end to end: publishing one writes durable rows inside the caller's transaction — database I/O. Publish it through {nameof(IUnitOfWorkTeventPublisher.PublishAsync)}.");
      //todo:urgent: a synchronous wait on asynchronous handlers, inside the caller's unit of work: it stalls while the thread
      //   pool is busy. See dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
#pragma warning disable VSTHRD002 // The synchronous Publish, over participation's handlers, which may be asynchronous.
      PublishCoreAsync(wrappedTevent, CancellationToken.None).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
   }

   public async Task PublishAsync(ITevent tevent, CancellationToken cancellationToken = default) => await PublishCoreAsync(PublisherTevent.Wrapped(tevent), cancellationToken).caf();

   //Every tevent is wrapped before routing: a tevent published without a publisher-identifying wrapper is wrapped by the publish methods above, and routing operates on the wrapper's type.
   async Task PublishCoreAsync(IPublisherTevent<ITevent> wrappedTevent, CancellationToken cancellationToken)
   {
      State.Assert(Transaction.Current != null,
                   () => $"{nameof(IUnitOfWorkTeventPublisher)} publishes within the caller's unit of work, and there is no ambient transaction — no unit of work to publish within. Run the caller through ExecuteUnitOfWork, or publish through {nameof(IIndependentTeventPublisher)}, which runs each publish as its own unit of work.");
      State.Assert(!_observationDispatcher.HasStopped,
                   () => $"The LocalTessagingEngine has stopped ({nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}), so it publishes no more tevents: no observer would observe {wrappedTevent.Tevent.GetType().FullName}. Publish before stopping the engine.");
      var unitOfWork = UnitOfWorkResolver.From(_scopeResolver);
      var remoteDelivery = RemoteDeliveryFor(wrappedTevent, cancellationToken);
      TessageInspector.AssertValidToExecuteLocally(wrappedTevent);
      //Observation observes committed facts only: the tevent is queued for its observers, with the rest of this unit of work's
      //tevents, when it commits - a rolled-back publish is never observed - and dispatched off-thread. It is collected before
      //participation runs, so a tevent a participation handler publishes in response comes after this one: observers see cause
      //before consequence.
      _observationDispatcher.QueueAtTheCommitOf(unitOfWork, wrappedTevent);
      await _executor.ExecuteTeventHandlersAsync(wrappedTevent, unitOfWork, cancellationToken).caf();
      if(remoteDelivery != null) await remoteDelivery().caf();
   }

   ///<summary>The remote delivery the tevent's declared contract selects — resolved and validated before participation dispatches,<br/>
   /// so an invalid or unroutable publish fails before any handler runs. Null when the tevent travels by participation alone:<br/>
   /// its type declares no remotability, or the endpoint wires no remote delivery at all.</summary>
   Func<Task>? RemoteDeliveryFor(IPublisherTevent<ITevent> wrappedTevent, CancellationToken cancellationToken)
   {
      switch(wrappedTevent)
      {
         case IPublisherTevent<IExactlyOnceTevent> exactlyOnceTevent:
            if(_exactlyOnceDeliveryLeg is not {} exactlyOnceDeliveryLeg)
               return NoRemoteDeliveryOnThisDeliberatelyInProcessEndpoint(exactlyOnceTevent.Tevent, unwiredLeg: "the exactly-once delivery leg (the outbox, wired by exactly-once Tessaging on a database-backed foundation)");
            AssertValidToPublishToOtherEndpoints(exactlyOnceTevent);
            return async () => await exactlyOnceDeliveryLeg.PublishTransactionallyAsync(exactlyOnceTevent, cancellationToken).caf();
         case IPublisherTevent<IRemotableTevent> bestEffortTevent:
            if(_bestEffortDeliveryLeg is not {} bestEffortDeliveryLeg)
               return NoRemoteDeliveryOnThisDeliberatelyInProcessEndpoint(bestEffortTevent.Tevent, unwiredLeg: "the best-effort delivery leg (wired by distributed and exactly-once Tessaging alike)");
            AssertValidToPublishToOtherEndpoints(bestEffortTevent);
            return () =>
            {
               bestEffortDeliveryLeg.PublishBestEffort(bestEffortTevent);
               return Task.CompletedTask;
            };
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
   Func<Task>? NoRemoteDeliveryOnThisDeliberatelyInProcessEndpoint(ITevent tevent, string unwiredLeg)
   {
      State.Assert(_exactlyOnceDeliveryLeg == null && _bestEffortDeliveryLeg == null,
                   () => $"Publishing {tevent.GetType().FullName} demands {unwiredLeg}, which this endpoint does not wire — even though it wires other remote tevent delivery, so its subscribers may be remote. A tevent whose contract needs a delivery leg the endpoint did not wire is a publish error, never a silent downgrade: wire the missing leg, or publish a tevent whose type does not demand it.");
      return null;
   }
}
