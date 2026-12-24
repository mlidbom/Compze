using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private;

sealed class TessageBusHandlerRegistrar : HandlerRegistrar, ITessageBusHandlerRegistrar, IExactlyOnceTommandHandlerRegistrar, IExactlyOnceTeventHandlerRegistrar, IBestEffortTeventHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   internal TessageBusHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public IExactlyOnceTommandHandlerRegistrar ExactlyOnceTommands => this;
   public IExactlyOnceTeventHandlerRegistrar ExactlyOnceTevents => this;
   public IBestEffortTeventHandlerRegistrar BestEffortTevents => this;

   public void AllowMissingDependencies()
   {
      AssertCallbackActive();
      _registrations.AllowMissingDependencies();
   }

   public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand =>
      ExactlyOnceTommands.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   public IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand =>
      ExactlyOnceTommands.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Synchronous(handler), order, transactionTimeout);

   IExactlyOnceTommandHandlerRegistrar IExactlyOnceTommandHandlerRegistrar.Register<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout)
   {
      AssertCallbackActive();
      _registrations.AddVoidTommandHandler(handler, order, transactionTimeout);
      return this;
   }

   IExactlyOnceTeventHandlerRegistrar IExactlyOnceTeventHandlerRegistrar.ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      ExactlyOnceTevents.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   IExactlyOnceTeventHandlerRegistrar IExactlyOnceTeventHandlerRegistrar.ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      ExactlyOnceTevents.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(handler), order, transactionTimeout);

   IExactlyOnceTeventHandlerRegistrar IExactlyOnceTeventHandlerRegistrar.Register<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout)
   {
      AssertCallbackActive();
      AssertExactlyOnceSubscription<TTevent>();
      _registrations.AddTeventHandler(handler, order, transactionTimeout);
      return this;
   }

   IBestEffortTeventHandlerRegistrar IBestEffortTeventHandlerRegistrar.ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      BestEffortTevents.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   IBestEffortTeventHandlerRegistrar IBestEffortTeventHandlerRegistrar.ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) =>
      BestEffortTevents.Register(TessageHandler<TTevent, IUnitOfWorkResolver>.Synchronous(handler), order, transactionTimeout);

   IBestEffortTeventHandlerRegistrar IBestEffortTeventHandlerRegistrar.Register<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout)
   {
      AssertCallbackActive();
      AssertBestEffortSubscription<TTevent>();
      _registrations.AddTeventHandler(handler, order, transactionTimeout);
      return this;
   }

   static void AssertExactlyOnceSubscription<TTevent>() where TTevent : ITevent =>
      State.Assert(IsExactlyOnceSubscription<TTevent>(),
                   $"A subscription to {typeof(TTevent).FullName} does not demand exactly-once delivery, so it belongs in {nameof(BestEffortTevents)} or RegisterBestEffortTeventHandlers.");

   static void AssertBestEffortSubscription<TTevent>() where TTevent : ITevent =>
      State.Assert(!IsExactlyOnceSubscription<TTevent>(),
                   $"A subscription to {typeof(TTevent).FullName} demands exactly-once delivery, so it belongs in {nameof(ExactlyOnceTevents)} or RegisterExactlyOnceTeventHandlers.");

   static bool IsExactlyOnceSubscription<TTevent>() where TTevent : ITevent =>
      PublisherTevent.GetWrapperInterfaceType(typeof(TTevent)).Is<IPublisherTevent<IExactlyOnceTevent>>();
}
