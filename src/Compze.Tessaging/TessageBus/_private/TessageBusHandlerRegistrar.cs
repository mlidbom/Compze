using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

sealed class TessageBusHandlerRegistrar : HandlerRegistrar, ITessageBusHandlerRegistrar, IExactlyOnceTommandHandlerRegistrar, IExactlyOnceTeventHandlerRegistrar, IBestEffortTeventHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   internal TessageBusHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public IExactlyOnceTommandHandlerRegistrar ExactlyOnceTommands => this;
   public IExactlyOnceTeventHandlerRegistrar ExactlyOnceTevents => this;
   public IBestEffortTeventHandlerRegistrar BestEffortTevents => this;

   public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand =>
      RegisterExactlyOnceTommandHandler(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand =>
      RegisterExactlyOnceTommandHandler(TessageHandler<TTommand, IUnitOfWorkResolver>.Synchronous(handler), order, transactionTimeout);

   IExactlyOnceTommandHandlerRegistrar RegisterExactlyOnceTommandHandler<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddVoidTommandHandler(handler, order, transactionTimeout);
      return this;
   }

   IExactlyOnceTeventHandlerRegistrar IExactlyOnceTeventHandlerRegistrar.ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      RegisterExactlyOnceTeventHandler(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   IExactlyOnceTeventHandlerRegistrar IExactlyOnceTeventHandlerRegistrar.ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      RegisterExactlyOnceTeventHandler(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(handler), order, transactionTimeout);

   IExactlyOnceTeventHandlerRegistrar RegisterExactlyOnceTeventHandler<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTevent : ITevent
   {
      AssertUsedOnlyInsideItsCallback();
      AssertSubscriptionDemandsExactlyOnceDelivery<TTevent>();
      _registrations.AddTeventHandler(handler, order, transactionTimeout);
      return this;
   }

   IBestEffortTeventHandlerRegistrar IBestEffortTeventHandlerRegistrar.ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      RegisterBestEffortTeventHandler(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   IBestEffortTeventHandlerRegistrar IBestEffortTeventHandlerRegistrar.ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      RegisterBestEffortTeventHandler(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(handler), order, transactionTimeout);

   IBestEffortTeventHandlerRegistrar RegisterBestEffortTeventHandler<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTevent : ITevent
   {
      AssertUsedOnlyInsideItsCallback();
      AssertSubscriptionDoesNotDemandExactlyOnceDelivery<TTevent>();
      _registrations.AddTeventHandler(handler, order, transactionTimeout);
      return this;
   }

   static void AssertSubscriptionDemandsExactlyOnceDelivery<TTevent>() where TTevent : ITevent =>
      State.Assert(SubscriptionDemandsExactlyOnceDelivery<TTevent>(),
                   () => $"A subscription to {typeof(TTevent).FullName} does not demand exactly-once delivery, so it belongs in {nameof(BestEffortTevents)} or RegisterBestEffortTeventHandlers.");

   static void AssertSubscriptionDoesNotDemandExactlyOnceDelivery<TTevent>() where TTevent : ITevent =>
      State.Assert(!SubscriptionDemandsExactlyOnceDelivery<TTevent>(),
                   () => $"A subscription to {typeof(TTevent).FullName} demands exactly-once delivery, so it belongs in {nameof(ExactlyOnceTevents)} or RegisterExactlyOnceTeventHandlers.");

   static bool SubscriptionDemandsExactlyOnceDelivery<TTevent>() where TTevent : ITevent =>
      PublisherTevent.WrapperTypeMatchingAllWrappingsOf(typeof(TTevent)).Is<IPublisherTevent<IExactlyOnceTevent>>();
}
