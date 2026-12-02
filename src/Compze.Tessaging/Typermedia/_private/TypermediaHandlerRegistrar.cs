using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

sealed class TypermediaHandlerRegistrar : ITypermediaHandlerRegistrar, ITypermediaTommandHandlerRegistrar, ITueryHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;
   bool _callbackHasEnded;

   public ITypermediaTommandHandlerRegistrar Tommands => this;
   public ITueryHandlerRegistrar Tueries => this;

   internal TypermediaHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, Task> handler) where TTommand : ITommand
   {
      AssertUsedOnlyInsideItsCallback();
      AssertTommandIsANavigatedKind<TTommand>();
      //Typermedia handlers receive no token yet: see src/Compze.Tessaging/dev_docs/TODO/remote-typermedia-calls-deadlines-cancellation-and-stopping.md.
      _registrations.AddVoidTommandHandler<TTommand>((tommand, unitOfWork, _) => handler(tommand, unitOfWork));
      return this;
   }

   public ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, Task<TResult>> handler) where TTommand : ITommand<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddTommandHandlerWithResult(handler);
      return this;
   }

   public ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, Task<TResult>> handler) where TTuery : ITuery<TResult> where TResult : class
   {
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddTueryHandler(handler);
      return this;
   }

   internal void EndCallback() => _callbackHasEnded = true;

   void AssertUsedOnlyInsideItsCallback() =>
      State.Assert(!_callbackHasEnded,
                   () => $"This {nameof(TypermediaHandlerRegistrar)}'s declaration callback has ended, and the registrar exists only inside it: the callback's end is the registration's end, so nothing can hold a registrar and mutate the engine later. Declare every handler inside the {nameof(LocalTessagingEngineBuilder.RegisterTypermediaHandlers)} callback.");

   static void AssertTommandIsANavigatedKind<TTommand>() where TTommand : ITommand =>
      State.Assert(!typeof(TTommand).Is<IExactlyOnceTommand>(),
                   () => $"{typeof(TTommand).FullName} is an exactly-once tommand: it is sent through the bus, not navigated, so its handler is the bus's. Register it through {nameof(LocalTessagingEngineBuilder.RegisterTessageBusHandlers)}.");
}
