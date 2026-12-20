using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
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
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.HandlerRegistration;

///<summary>One method that takes an <see cref="ILocalTessagingEngineBuilder"/> declares an application's handlers and<br/>
/// observers, unchanged, for a plain container's engine and for an endpoint's.</summary>
public class Given_one_method_declaring_an_applications_handlers_and_observers : UniversalTestBase
{
   const int PublishedNumber = 7;
   const int TueryResult = 42;

   readonly List<int> _handledNumbers = [];
   readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observerGate));

   void RegisterHandlersAndObservers(ILocalTessagingEngineBuilder engine) => engine
      .RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((INumberTevent.Published published) => _handledNumbers.Add(published.Number)))
      .RegisterTypermediaHandlers(handle => handle.Tueries.ForTuery((ApplicationTuery _) => new NumberResource { Value = TueryResult }))
      .ObserveTevents(observe => observe.ForTevent((INumberTevent.Published _) => _observerGate.AwaitPassThrough()));

   async Task PublishNumberAndAwaitObservationAsync(IRootResolver rootResolver)
   {
      await rootResolver.Resolve<IIndependentTeventPublisher>().PublishAsync(new NumberPublished(PublishedNumber));
      await _observerGate.AwaitPassedThroughCountEqualToAsync(1);
   }

   public class composed_into_a_plain_container : Given_one_method_declaring_an_applications_handlers_and_observers
   {
      readonly IDependencyInjectionContainer _container;

      public composed_into_a_plain_container()
      {
         var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         builder.Registrar.LocalTessagingEngine(RegisterHandlersAndObservers);
         _container = builder.Build();
      }

      protected override async Task InitializeAsyncInternal() => await PublishNumberAndAwaitObservationAsync(_container.RootResolver);
      protected override async Task DisposeAsyncInternal()
      {
         await _container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
         await _container.DisposeAsync();
      }

      [PCT] public void its_tevent_handler_handled_the_published_tevent() => _handledNumbers.Must().SequenceEqual([PublishedNumber]);
      [PCT] public void its_observer_observed_the_published_tevent() => _observerGate.Passed.Must().Be(1);
      [PCT] public void its_tuery_handler_returns_the_tuery_result() =>
         _container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new ApplicationTuery()).Value.Must().Be(TueryResult);
   }

   public class declared_by_an_endpoint : Given_one_method_declaring_an_applications_handlers_and_observers
   {
      readonly TestingEndpointHost _host;
      readonly BestEffortEndpoint _endpoint;

      public declared_by_an_endpoint()
      {
         _host = CurrentTestsEndpointHost.Create();
         _endpoint = _host.RegisterEndpoint(new ApplicationEndpointDeclaration(this));
      }

      protected override async Task InitializeAsyncInternal()
      {
         await _host.StartAsync();
         await PublishNumberAndAwaitObservationAsync(_endpoint.ServiceLocator);
      }

      protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

      [PCT] public void its_tevent_handler_handled_the_published_tevent() => _handledNumbers.Must().SequenceEqual([PublishedNumber]);
      [PCT] public void its_observer_observed_the_published_tevent() => _observerGate.Passed.Must().Be(1);
      [PCT] public void its_tuery_handler_returns_the_tuery_result() =>
         _endpoint.ServiceLocator.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new ApplicationTuery()).Value.Must().Be(TueryResult);

      class ApplicationEndpointDeclaration : BestEffortEndpointDeclaration<ApplicationEndpointDeclaration>, IEndpointIdentity
      {
         public static string Name => "TheApplication";
         public static EndpointId Id => new(Guid.Parse("6D1B5E39-0A47-4C8E-9F26-B3E8D7A41C05"));

         readonly declared_by_an_endpoint _specification;

         internal ApplicationEndpointDeclaration(declared_by_an_endpoint specification) => _specification = specification;

         protected override void Declare(BestEffortEndpointBuilder endpoint) => _specification.RegisterHandlersAndObservers(endpoint);
      }
   }

   interface INumberTevent : ITevent
   {
      int Number { get; }

      interface Published : INumberTevent;
   }

   sealed class NumberPublished(int number) : INumberTevent.Published
   {
      public int Number { get; } = number;
   }

   sealed class ApplicationTuery : StrictlyLocal.Tueries.StrictlyLocalTuery<ApplicationTuery, NumberResource>;
}
