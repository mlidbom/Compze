using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

sealed class TessageBusHandlerRegistrar : ITessageBusHandlerRegistrar, IExactlyOnceTommandHandlerRegistrar, IExactlyOnceTeventHandlerRegistrar, IBestEffortTeventHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;
   bool _callbackHasEnded;

   internal TessageBusHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public IExactlyOnceTommandHandlerRegistrar ExactlyOnceTommands => this;
   public IExactlyOnceTeventHandlerRegistrar ExactlyOnceTevents => this;
   public IBestEffortTeventHandlerRegistrar BestEffortTevents => this;

   public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddVoidTommandHandler(handler, order, transactionTimeout);
      return this;
   }

   IExactlyOnceTeventHandlerRegistrar IExactlyOnceTeventHandlerRegistrar.ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout)
   {
      AssertUsedOnlyInsideItsCallback();
      AssertSubscriptionDemandsExactlyOnceDelivery<TTevent>();
      _registrations.AddTeventHandler(handler, order, transactionTimeout);
      return this;
   }

   IBestEffortTeventHandlerRegistrar IBestEffortTeventHandlerRegistrar.ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout)
   {
      AssertUsedOnlyInsideItsCallback();
      AssertSubscriptionDoesNotDemandExactlyOnceDelivery<TTevent>();
      _registrations.AddTeventHandler(handler, order, transactionTimeout);
      return this;
   }

   internal void EndCallback() => _callbackHasEnded = true;

   void AssertUsedOnlyInsideItsCallback() =>
      State.Assert(!_callbackHasEnded,
                   () => $"This {nameof(TessageBusHandlerRegistrar)}'s declaration callback has ended, and the registrar exists only inside it: the callback's end is the registration's end, so nothing can hold a registrar and mutate the engine later. Declare every handler inside the {nameof(LocalTessagingEngineBuilder.RegisterTessageBusHandlers)} callback.");

   static void AssertSubscriptionDemandsExactlyOnceDelivery<TTevent>() where TTevent : ITevent =>
      State.Assert(SubscriptionDemandsExactlyOnceDelivery<TTevent>(),
                   () => $"A subscription to {typeof(TTevent).FullName} does not demand exactly-once delivery, so it belongs in {nameof(BestEffortTevents)} or RegisterBestEffortTeventHandlers.");

   static void AssertSubscriptionDoesNotDemandExactlyOnceDelivery<TTevent>() where TTevent : ITevent =>
      State.Assert(!SubscriptionDemandsExactlyOnceDelivery<TTevent>(),
                   () => $"A subscription to {typeof(TTevent).FullName} demands exactly-once delivery, and exactly-once kinds are async end to end. Register an asynchronous handler through {nameof(ExactlyOnceTevents)} or RegisterExactlyOnceTeventHandlers.");

   static bool SubscriptionDemandsExactlyOnceDelivery<TTevent>() where TTevent : ITevent =>
      PublisherTevent.WrapperTypeMatchingAllWrappingsOf(typeof(TTevent)).Is<IPublisherTevent<IExactlyOnceTevent>>();
}
