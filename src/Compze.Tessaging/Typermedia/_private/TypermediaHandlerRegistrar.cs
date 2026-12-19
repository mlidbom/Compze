using Compze.DependencyInjection;
using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Typermedia._private;

sealed class TypermediaHandlerRegistrar : HandlerRegistrar, ITypermediaHandlerRegistrar, ITypermediaTommandHandlerRegistrar, INonTransactionalTypermediaTommandHandlerRegistrar, ITueryHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   public ITypermediaTommandHandlerRegistrar Tommands => this;
   public INonTransactionalTypermediaTommandHandlerRegistrar NonTransactionalTommands => this;
   public ITueryHandlerRegistrar Tueries => this;

   internal TypermediaHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler) where TTommand : ITommand =>
      RegisterVoidTommandHandler(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(handler));

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler) where TTommand : ITommand =>
      RegisterVoidTommandHandler(TessageHandler<TTommand, IUnitOfWorkResolver>.Synchronous(handler));

   ITypermediaTommandHandlerRegistrar RegisterVoidTommandHandler<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler) where TTommand : ITommand
   {
      AssertUsedOnlyInsideItsCallback();
      AssertTommandIsANavigatedKind<TTommand>();
      _registrations.AddVoidTommandHandler(handler);
      return this;
   }

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task<TResult>> handler) where TTommand : ITommand<TResult> where TResult : class =>
      RegisterTommandHandlerWithResult(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult>.Asynchronous(handler));

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, TResult> handler) where TTommand : ITommand<TResult> where TResult : class =>
      RegisterTommandHandlerWithResult(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult>.Synchronous(handler));

   ITypermediaTommandHandlerRegistrar RegisterTommandHandlerWithResult<TTommand, TResult>(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult> handler) where TTommand : ITommand<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      AssertTommandIsANavigatedKind<TTommand>();
      _registrations.AddTommandHandlerWithResult(handler);
      return this;
   }

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IScopeResolver, CancellationToken, Task> handler) where TTommand : INonTransactionalTypermediaTommand =>
      RegisterNonTransactionalVoidTommandHandler(TessageHandler<TTommand, IScopeResolver>.Asynchronous(handler));

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IScopeResolver, CancellationToken> handler) where TTommand : INonTransactionalTypermediaTommand =>
      RegisterNonTransactionalVoidTommandHandler(TessageHandler<TTommand, IScopeResolver>.Synchronous((tommand, scope) => handler(tommand, scope, TokenOfTheCallServedIn(scope))));

   INonTransactionalTypermediaTommandHandlerRegistrar RegisterNonTransactionalVoidTommandHandler<TTommand>(TessageHandler<TTommand, IScopeResolver> handler) where TTommand : INonTransactionalTypermediaTommand
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddNonTransactionalTypermediaVoidTommandHandler(handler);
      return this;
   }

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class =>
      RegisterNonTransactionalTommandHandlerWithResult(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Asynchronous(handler));

   public INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, CancellationToken, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class =>
      RegisterNonTransactionalTommandHandlerWithResult(TessageHandlerWithResult<TTommand, IScopeResolver, TResult>.Synchronous((tommand, scope) => handler(tommand, scope, TokenOfTheCallServedIn(scope))));

   INonTransactionalTypermediaTommandHandlerRegistrar RegisterNonTransactionalTommandHandlerWithResult<TTommand, TResult>(TessageHandlerWithResult<TTommand, IScopeResolver, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddNonTransactionalTypermediaTommandHandlerWithResult(handler);
      return this;
   }

   ///<summary>The token of the call a synchronous handler serves, which its scope's <see cref="IRemoteTypermediaCall"/> gives: a<br/>
   /// synchronous handler is run with no token of its own.</summary>
   static CancellationToken TokenOfTheCallServedIn(IScopeResolver scope) => scope.Resolve<IRemoteTypermediaCall>().CancellationToken;

   public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTuery : ITuery<TResult> where TResult : class =>
      RegisterTueryHandler(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Asynchronous(handler));

   public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, TResult> handler) where TTuery : ITuery<TResult> where TResult : class =>
      RegisterTueryHandler(TessageHandlerWithResult<TTuery, IScopeResolver, TResult>.Synchronous(handler));

   ITueryHandlerRegistrar RegisterTueryHandler<TTuery, TResult>(TessageHandlerWithResult<TTuery, IScopeResolver, TResult> handler) where TTuery : ITuery<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddTueryHandler(handler);
      return this;
   }

   static void AssertTommandIsANavigatedKind<TTommand>() where TTommand : ITommand
   {
      State.Assert(!typeof(TTommand).Is<IAtLeastOnceTommand>(),
                   $"{typeof(TTommand).FullName} is a TessageBus tommand: it is sent through the bus, not navigated, so its handler is the bus's. Register it through {nameof(ILocalTessagingEngineBuilder.RegisterTessageBusHandlers)}.");
      State.Assert(!typeof(TTommand).Is<INonTransactionalTypermediaTommand>(),
                   $"{typeof(TTommand).FullName} is an {nameof(INonTransactionalTypermediaTommand)}: its handler runs outside any unit of work. Register it through {nameof(ITypermediaHandlerRegistrar.NonTransactionalTommands)}, or an endpoint declaration's RegisterNonTransactionalTypermediaTommandHandlers.");
      State.Assert(!typeof(TTommand).Is<IRemotableTypermediaTommand>() || typeof(TTommand).Is<IAtMostOnceTypermediaTommand>(),
                   $"{typeof(TTommand).FullName} is an {nameof(IRemotableTypermediaTommand)} of neither kind: declare it an {nameof(IAtMostOnceTypermediaTommand)}, whose handler runs in a unit of work, or an {nameof(INonTransactionalTypermediaTommand)}, whose handler runs outside any.");
   }
}
