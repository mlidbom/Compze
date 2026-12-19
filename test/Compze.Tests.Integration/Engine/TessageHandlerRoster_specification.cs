using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Exceptions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1812 // Never-instantiated test message types exist only to be looked up

namespace Compze.Tests.Integration.Engine;

///<summary>The <see cref="TessageHandlerRoster"/>: the closed set of what one engine understands. Every lookup speaks one<br/>
/// language for a missing handler — <see cref="NoHandlerException"/> naming the tessage type, never a raw dictionary failure<br/>
/// (the two Type-keyed lookups the remote executor calls regressed to raw indexers once: KeyNotFoundException, retried<br/>
/// server-side). Tueries and tommands are single-handler kinds whose second registration explodes at declaration; the registrar<br/>
/// split routes each tommand kind to its sibling's registrar at declaration; and synchrony follows the type: a subscription<br/>
/// demanding exactly-once delivery explodes when declared with a synchronous handler.</summary>
public class TessageHandlerRoster_specification : UniversalTestBase
{
   IDependencyInjectionContainer? _container;

   protected TessageHandlerRoster ComposeContainerWithEngineAndGetItsRoster(Action<ILocalTessagingEngineBuilder> engine)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.LocalTessagingEngine(engine);
      _container = builder.Build();
      return _container.RootResolver.Resolve<TessageHandlerRoster>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null) await _container.StopTheEngineAndDisposeAsync();
   }

   public class with_nothing_declared_every_missing_handler_lookup_throws_NoHandlerException_naming_the_type : TessageHandlerRoster_specification
   {
      readonly TessageHandlerRoster _roster;
      public with_nothing_declared_every_missing_handler_lookup_throws_NoHandlerException_naming_the_type() =>
         _roster = ComposeContainerWithEngineAndGetItsRoster(_ => {});

      [PCT] public void the_tuery_handler_lookup() =>
         Invoking(() => _roster.GetTueryHandler(typeof(UnhandledTuery)))
            .Must().Throw<NoHandlerException>()
            .Which.Message.Must().Contain(typeof(UnhandledTuery).FullName!);

      [PCT] public void the_tommand_handler_with_result_lookup() =>
         Invoking(() => _roster.GetTommandHandlerWithResult(typeof(UnhandledTommandWithResult)))
            .Must().Throw<NoHandlerException>()
            .Which.Message.Must().Contain(typeof(UnhandledTommandWithResult).FullName!);

      [PCT] public void the_void_tommand_handler_lookup() =>
         Invoking(() => _roster.GetVoidTommandHandler(typeof(UnhandledVoidTommand)))
            .Must().Throw<NoHandlerException>()
            .Which.Message.Must().Contain(typeof(UnhandledVoidTommand).FullName!);

      ///<summary>Tevents are the multi-subscriber kind: zero matching handlers is a legal fan-out of zero, not a missing handler.</summary>
      [PCT] public void the_tevent_handler_lookup_returns_an_empty_list_rather_than_throwing() =>
         _roster.GetTeventHandlers(typeof(IPublisherTevent<ISampleTevent.Unsubscribed>)).Must().BeEmpty();
   }

   public class declaring_a_second_handler_for_a_single_handler_tessage_type_explodes_at_declaration_naming_the_type : TessageHandlerRoster_specification
   {
      [PCT] public void for_a_tuery_type() =>
         Invoking(() => ComposeContainerWithEngineAndGetItsRoster(engine => engine.RegisterTypermediaHandlers(handle => handle.Tueries
                          .ForTuery((HandledTuery _) => new Answer())
                          .ForTuery((HandledTuery _) => new Answer()))))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain(typeof(HandledTuery).FullName!).Contain("single-handler");

      [PCT] public void for_a_typermedia_tommand_type() =>
         Invoking(() => ComposeContainerWithEngineAndGetItsRoster(engine => engine.RegisterTypermediaHandlers(handle => handle.Tommands
                          .ForTommand((HandledVoidTommand _) => {})
                          .ForTommand((HandledVoidTommand _) => {}))))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain(typeof(HandledVoidTommand).FullName!).Contain("single-handler");
   }

   ///<summary>The registrar split partitions the tommand kinds by how they are served: the exactly-once tommand is sent<br/>
   /// through the bus, every other tommand kind is navigated. The bus registrar's constraints enforce its side statically —<br/>
   /// a synchronous exactly-once tommand handler is no longer even expressible — so the declaration-time protection left to pin<br/>
   /// is the typermedia registrar refusing the bus's kind.</summary>
   public class declaring_an_exactly_once_tommand_handler_through_the_typermedia_registrar : TessageHandlerRoster_specification
   {
      [PCT] public void explodes_at_declaration_pointing_to_the_TessageBus_registration_verb() =>
         Invoking(() => ComposeContainerWithEngineAndGetItsRoster(engine => engine.RegisterTypermediaHandlers(handle => handle.Tommands
                          .ForTommand((HandledExactlyOnceTommand _) => {}))))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain(typeof(HandledExactlyOnceTommand).FullName!).Contain(nameof(ILocalTessagingEngineBuilder.RegisterTessageBusHandlers));
   }

   public class declaring_a_best_effort_handler_for_a_subscription_demanding_exactly_once_delivery_explodes_at_declaration : TessageHandlerRoster_specification
   {
      [PCT] public void naming_the_subscribed_type_and_the_exactly_once_registrar_it_belongs_in() =>
         Invoking(() => ComposeContainerWithEngineAndGetItsRoster(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
                          .ForTevent((ISampleTevent.HandledExactlyOnce _) => {}))))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain(typeof(ISampleTevent.HandledExactlyOnce).FullName!).Contain(nameof(ITessageBusHandlerRegistrar.ExactlyOnceTevents));
   }

   protected class Answer;
   class UnhandledTuery : Remotable.NonTransactional.Tueries.Tuery<Answer>;
   class UnhandledTommandWithResult : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<Answer>;
   class UnhandledVoidTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;
   protected class HandledTuery : Remotable.NonTransactional.Tueries.Tuery<Answer>;
   protected class HandledVoidTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;
   protected class HandledExactlyOnceTommand : Remotable.ExactlyOnce.Tommand;
   ///<summary>The tevents the roster is asked about: one that is handled, and one nothing subscribes to.</summary>
   protected interface ISampleTevent : ITevent
   {
      ///<summary>A tevent whose handlers are registered for exactly-once delivery.</summary>
      interface HandledExactlyOnce : ISampleTevent, IExactlyOnceTevent;
      ///<summary>A tevent nothing subscribes to.</summary>
      interface Unsubscribed : ISampleTevent;
   }
}
