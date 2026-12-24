using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;
using static Compze.Tessaging.Engine.HandlerRegistration._private.HandlerBinder<Compze.DependencyInjection.Abstractions.IScopeResolver>;

namespace Compze.Tessaging.Typermedia._private;

sealed class TypermediaHandlerRegistrar : HandlerRegistrar, ITypermediaHandlerRegistrar, ITypermediaTommandHandlerRegistrar, INonTransactionalTypermediaTommandHandlerRegistrar, ITueryHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   public ITypermediaTommandHandlerRegistrar Tommands => this;
   public INonTransactionalTypermediaTommandHandlerRegistrar NonTransactionalTommands => this;
   public ITueryHandlerRegistrar Tueries => this;

   internal TypermediaHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler) where TTommand : ITommand =>
      Tommands.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(handler));

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler) where TTommand : ITommand =>
      Tommands.Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Synchronous(handler));

   ITypermediaTommandHandlerRegistrar ITypermediaTommandHandlerRegistrar.Register<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler)
   {
      AssertCallbackActive();
      AssertTransactionalTypermediaTommand<TTommand>();
      _registrations.AddVoidTommandHandler(handler);
      return this;
   }

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task<TResult>> handler) where TTommand : ITommand<TResult> where TResult : class =>
      Tommands.Register(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult>.Asynchronous(handler));

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, TResult> handler) where TTommand : ITommand<TResult> where TResult : class =>
      Tommands.Register(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult>.Synchronous(handler));

   ITypermediaTommandHandlerRegistrar ITypermediaTommandHandlerRegistrar.Register<TTommand, TResult>(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult> handler)
   {
      AssertCallbackActive();
      AssertTransactionalTypermediaTommand<TTommand>();
      _registrations.AddTommandHandlerWithResult(handler);
      return this;
   }

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IScopeResolver, CancellationToken, Task> handler) where TTommand : INonTransactionalTypermediaTommand =>
      NonTransactionalTommands.Register(TessageHandler<TTommand, IScopeResolver>.Asynchronous(handler));

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IScopeResolver, CancellationToken> handler) where TTommand : INonTransactionalTypermediaTommand =>
      NonTransactionalTommands.Register(TessageHandler<TTommand, IScopeResolver>.Synchronous(Bind(handler).BindRemoteCallToken()));

   INonTransactionalTypermediaTommandHandlerRegistrar INonTransactionalTypermediaTommandHandlerRegistrar.Register<TTommand>(TessageHandler<TTommand, IScopeResolver> handler)
   {
      AssertCallbackActive();
      _registrations.AddNonTransactionalTypermediaVoidTommandHandler(handler);
      return this;
   }

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class =>
      NonTransactionalTommands.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(handler));

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, CancellationToken, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class =>
      NonTransactionalTommands.Register(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous(Bind(handler).BindRemoteCallToken()));

   INonTransactionalTypermediaTommandHandlerRegistrar INonTransactionalTypermediaTommandHandlerRegistrar.Register<TTommand, TResult>(TessageHandlerWithResult<TTommand, IScopeResolver, TResult> handler)
   {
      AssertCallbackActive();
      _registrations.AddNonTransactionalTypermediaTommandHandlerWithResult(handler);
      return this;
   }

   public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTuery : ITuery<TResult> where TResult : class =>
      Tueries.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(handler));

   public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, TResult> handler) where TTuery : ITuery<TResult> where TResult : class =>
      Tueries.Register(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(handler));

   ITueryHandlerRegistrar ITueryHandlerRegistrar.Register<TTuery, TResult>(TessageHandlerWithResult<TTuery, IScopeResolver, TResult> handler)
   {
      AssertCallbackActive();
      _registrations.AddTueryHandler(handler);
      return this;
   }

   static void AssertTransactionalTypermediaTommand<TTommand>() where TTommand : ITommand
   {
      State.Assert(!typeof(TTommand).Is<IAtLeastOnceTommand>(),
                   $"{typeof(TTommand).FullName} is a TessageBus tommand: it is sent through the bus, not navigated, so its handler is the bus's. Register it through {nameof(ILocalTessagingEngineBuilder.RegisterTessageBusHandlers)}.");
      State.Assert(!typeof(TTommand).Is<INonTransactionalTypermediaTommand>(),
                   $"{typeof(TTommand).FullName} is an {nameof(INonTransactionalTypermediaTommand)}: its handler runs outside any unit of work. Register it through {nameof(ITypermediaHandlerRegistrar.NonTransactionalTommands)}, or an endpoint declaration's RegisterNonTransactionalTypermediaTommandHandlers.");
      State.Assert(!typeof(TTommand).Is<IRemotableTypermediaTommand>() || typeof(TTommand).Is<IAtMostOnceTypermediaTommand>(),
                   $"{typeof(TTommand).FullName} is an {nameof(IRemotableTypermediaTommand)} of neither kind: declare it an {nameof(IAtMostOnceTypermediaTommand)}, whose handler runs in a unit of work, or an {nameof(INonTransactionalTypermediaTommand)}, whose handler runs outside any.");
   }
}
