using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.HandlerRegistration;

///<summary>A container with a LocalTessagingEngine and no endpoint is built by the application, so the engine has no build of its own<br/>
/// to fail. A handler whose parameters the container can't supply fails the engine's first use instead, whichever handler that would run.</summary>
public class Given_a_container_without_an_endpoint_that_cannot_supply_what_a_handler_depends_on : UniversalTestBase
{
   const int TueryResult = 42;

   static IDependencyInjectionContainer BuildContainer(Action<ILocalTessagingEngineBuilder> declareEngine)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Scoped.For<Complete>().CreatedBy(() => new Complete()),
                                 Scoped.For<Incomplete>().CreatedBy((IUnregistered _) => new Incomplete()))
             .LocalTessagingEngine(declareEngine);
      return builder.Build();
   }

   ///<summary>The message of the <see cref="InvalidOperationException"/> that <paramref name="useTheEngine"/> fails with. Autofac wraps what a<br/>
   /// component's creation throws in exceptions of its own.</summary>
   static string GetFailureMessage(Action useTheEngine)
   {
      var failure = Invoking(useTheEngine).Must().Throw<Exception>().Which;
      while(failure is not InvalidOperationException && failure.InnerException is {} cause) failure = cause;
      return failure.Must().BeAssignableTo<InvalidOperationException>().Actual.Message;
   }

   static void DeclareHandlersThatLackNothing(ILocalTessagingEngineBuilder engine) => engine
      .RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((IHandledTevent _, Complete _) => {}))
      .RegisterTypermediaHandlers(handle => handle.Tueries.ForTuery((HandledTuery _, Complete _) => new NumberResource { Value = TueryResult }));

   public class because_a_tuery_handler_takes_a_component_that_depends_on_what_nobody_registered : Given_a_container_without_an_endpoint_that_cannot_supply_what_a_handler_depends_on
   {
      readonly IDependencyInjectionContainer _container = BuildContainer(engine =>
      {
         DeclareHandlersThatLackNothing(engine);
         engine.RegisterTypermediaHandlers(handle => handle.Tueries.ForTuery((LackingTuery _, Incomplete _) => new NumberResource()));
      });

      protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

      [PCT] public void publishing_a_tevent_that_another_handler_handles_fails_naming_the_handler_and_the_path_to_what_is_missing() =>
         MustNameTheHandlerAndWhatIsMissing(() => _container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(new HandledTevent()));

      [PCT] public void publishing_again_fails_too()
      {
         var publisher = _container.RootResolver.Resolve<IIndependentTeventPublisher>();
         Invoking(() => publisher.Publish(new HandledTevent())).Must().Throw<Exception>();
         MustNameTheHandlerAndWhatIsMissing(() => publisher.Publish(new HandledTevent()));
      }

      [PCT] public void executing_a_tuery_that_another_handler_handles_fails_naming_the_handler_and_the_path_to_what_is_missing() =>
         MustNameTheHandlerAndWhatIsMissing(() => _container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new HandledTuery()));

      [PCT] public void resolving_the_engine_fails_naming_the_handler_and_the_path_to_what_is_missing() =>
         MustNameTheHandlerAndWhatIsMissing(() => _container.RootResolver.Resolve<ILocalTessagingEngine>());

      static void MustNameTheHandlerAndWhatIsMissing(Action useTheEngine)
      {
         var message = GetFailureMessage(useTheEngine);
         message.Must().Contain(typeof(LackingTuery).FullName!);
         message.Must().Contain($"{typeof(Incomplete).FullName} -> {typeof(IUnregistered).FullName}");
         message.Must().NotContain(typeof(HandledTuery).FullName!);
      }
   }

   public class because_an_observer_takes_what_nobody_registered : Given_a_container_without_an_endpoint_that_cannot_supply_what_a_handler_depends_on
   {
      readonly IDependencyInjectionContainer _container = BuildContainer(engine =>
      {
         DeclareHandlersThatLackNothing(engine);
         engine.ObserveTevents(observe => observe.ForTevent((IObservedTevent _, IUnregistered _) => {}));
      });

      protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

      [PCT] public void publishing_a_tevent_that_it_does_not_observe_fails_naming_what_it_observes_and_what_is_missing()
      {
         var message = GetFailureMessage(() => _container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(new HandledTevent()));
         message.Must().Contain(typeof(IObservedTevent).FullName!);
         message.Must().Contain(typeof(IUnregistered).FullName!);
      }
   }

   public class but_only_what_no_handler_depends_on_lacks_something : Given_a_container_without_an_endpoint_that_cannot_supply_what_a_handler_depends_on
   {
      //The container registers Incomplete too, which no handler takes.
      readonly IDependencyInjectionContainer _container = BuildContainer(DeclareHandlersThatLackNothing);

      protected override async Task DisposeAsyncInternal() => await StopEngineAndDisposeAsync(_container);

      [PCT] public void its_handlers_run() =>
         _container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new HandledTuery()).Value.Must().Be(TueryResult);
   }

   public class but_it_allows_handlers_with_missing_dependencies : Given_a_container_without_an_endpoint_that_cannot_supply_what_a_handler_depends_on
   {
      readonly IDependencyInjectionContainer _container;
      readonly IIndependentLocalTypermediaNavigator _navigator;

      public but_it_allows_handlers_with_missing_dependencies()
      {
         _container = BuildContainer(engine =>
         {
            engine.AllowHandlersWithMissingDependencies();
            DeclareHandlersThatLackNothing(engine);
            engine.RegisterTypermediaHandlers(handle => handle.Tueries.ForTuery((LackingTuery _, Incomplete _) => new NumberResource()));
         });
         _navigator = _container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>();
      }

      protected override async Task DisposeAsyncInternal() => await StopEngineAndDisposeAsync(_container);

      [PCT] public void a_handler_that_lacks_nothing_runs() => _navigator.Execute(new HandledTuery()).Value.Must().Be(TueryResult);

      [PCT] public void a_handler_that_lacks_something_fails_when_it_runs() => Invoking(() => _navigator.Execute(new LackingTuery())).Must().Throw<Exception>();
   }

   static async Task StopEngineAndDisposeAsync(IDependencyInjectionContainer container)
   {
      await container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
      await container.DisposeAsync();
   }

   interface IHandledTevent : ITevent;
   sealed class HandledTevent : IHandledTevent;

   interface IObservedTevent : ITevent;

   sealed class HandledTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<HandledTuery, NumberResource>;
   sealed class LackingTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<LackingTuery, NumberResource>;

   sealed class Complete;

   interface IUnregistered;

   sealed class Incomplete;
}
