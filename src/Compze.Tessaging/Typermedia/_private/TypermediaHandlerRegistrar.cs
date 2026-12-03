using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

sealed class TypermediaHandlerRegistrar : HandlerRegistrar, ITypermediaHandlerRegistrar, ITypermediaTommandHandlerRegistrar, ITueryHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   public ITypermediaTommandHandlerRegistrar Tommands => this;
   public ITueryHandlerRegistrar Tueries => this;

   internal TypermediaHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler) where TTommand : ITommand
   {
      AssertUsedOnlyInsideItsCallback();
      AssertTommandIsANavigatedKind<TTommand>();
      _registrations.AddVoidTommandHandler(handler);
      return this;
   }

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task<TResult>> handler) where TTommand : ITommand<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddTommandHandlerWithResult(handler);
      return this;
   }

   public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTuery : ITuery<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddTueryHandler(handler);
      return this;
   }

   static void AssertTommandIsANavigatedKind<TTommand>() where TTommand : ITommand =>
      State.Assert(!typeof(TTommand).Is<IExactlyOnceTommand>(),
                   () => $"{typeof(TTommand).FullName} is an exactly-once tommand: it is sent through the bus, not navigated, so its handler is the bus's. Register it through {nameof(LocalTessagingEngineBuilder.RegisterTessageBusHandlers)}.");
}
