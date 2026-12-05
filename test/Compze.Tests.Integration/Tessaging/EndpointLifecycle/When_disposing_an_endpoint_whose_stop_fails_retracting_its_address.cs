using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Tests.Integration.InProcess;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>Disposing an endpoint whose stop fails, here because an <see cref="IEndpointAddressAnnouncer"/> it announced its address to<br/>
/// fails to retract it: the disposal throws the failure the stop ended on, and every other failure it meets after it, so that<br/>
/// no later failure hides the stop's.</summary>
public class When_disposing_an_endpoint_whose_stop_fails_retracting_its_address : UniversalTestBase
{
   readonly InvalidOperationException _retractionFailure = new("The announcer failed to retract the endpoint's address.");
   private protected InvalidOperationException? ComponentDisposalFailure;
   private protected InvalidOperationException? ObserverFailure;
   BestEffortEndpoint? _endpoint;
   private protected Exception DisposalFailure = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _endpoint = new Failing(ComponentDisposalFailure, ObserverFailure).Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                                              CurrentTestsBestEffortEnvironment.AnnouncingItsAddressTo(new AnnouncerFailingToRetract(_retractionFailure)));
      await _endpoint.StartAsync();
      if(ComponentDisposalFailure != null) _endpoint.ServiceLocator.Resolve<ComponentFailingToDispose>();
      if(ObserverFailure != null) await _endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MySpecialGreetingRequestedTevent());

      DisposalFailure = (await InvokingAsync(() => _endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<Exception>()).Which;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_endpoint != null) await _endpoint.DisposeAsync(); //Only when the specification failed before its disposal: a second disposal does nothing.
      await base.DisposeAsyncInternal();
   }

   [PCT] public void the_disposal_throws_the_retraction_failure_the_stop_ended_on() => DisposalFailure.Must().Be(_retractionFailure);

   public class and_disposing_a_component_of_its_container_fails : When_disposing_an_endpoint_whose_stop_fails_retracting_its_address
   {
      public and_disposing_a_component_of_its_container_fails() => ComponentDisposalFailure = new("The component failed to dispose.");

      [PCT] public void the_disposal_throws_the_retraction_failure_then_the_component_disposal_failure() =>
         DisposalFailure.Must().Satisfy(it => it is AggregateException aggregate && aggregate.InnerExceptions.SequenceEqual([_retractionFailure, ComponentDisposalFailure!]));
   }

   public class and_one_of_its_tevent_observers_failed : When_disposing_an_endpoint_whose_stop_fails_retracting_its_address
   {
      public and_one_of_its_tevent_observers_failed() => ObserverFailure = new("The observer failed.");

      [PCT] public void the_disposal_throws_the_retraction_failure_then_the_observer_failure() =>
         DisposalFailure.Must().Satisfy(it => it is AggregateException aggregate && aggregate.Flatten().InnerExceptions.SequenceEqual([_retractionFailure, ObserverFailure!]));
   }

   ///<summary>An endpoint whose container holds a <see cref="ComponentFailingToDispose"/> when there is a<br/>
   /// <paramref name="componentDisposalFailure"/>, and whose tevent observer fails with <paramref name="observerFailure"/> when<br/>
   /// there is one.</summary>
   sealed class Failing(Exception? componentDisposalFailure, Exception? observerFailure) : BestEffortEndpointDeclaration<Failing>, IEndpointIdentity
   {
      public static string Name => nameof(Failing);
      public static EndpointId Id { get; } = new(Guid.Parse("4c4f02e6-6f43-4d3b-9a1e-2a8a51f7b6d3"));

      readonly Exception? _componentDisposalFailure = componentDisposalFailure;
      readonly Exception? _observerFailure = observerFailure;

      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireIntegrationTestTypeMappings();
         if(_componentDisposalFailure is {} failure)
            registrar.Register(Singleton.For<ComponentFailingToDispose>().CreatedBy(() => new ComponentFailingToDispose(failure)));
      }

      protected override void ObserveTevents(ITeventObservationRegistrar observe)
      {
         if(_observerFailure != null) observe.ForTevent<IMyGreetingRequestedTevent>(FailToObserve);
      }

      void FailToObserve(IMyGreetingRequestedTevent tevent, IScopeResolver scope) => throw _observerFailure!;
   }

   sealed class AnnouncerFailingToRetract : IEndpointAddressAnnouncer
   {
      readonly Exception _failure;
      internal AnnouncerFailingToRetract(Exception failure) => _failure = failure;
      public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address) {}
      public void RetractEndpointAddress(EndpointId endpointId) => throw _failure;
   }

   sealed class ComponentFailingToDispose : IDisposable
   {
      readonly Exception _failure;
      internal ComponentFailingToDispose(Exception failure) => _failure = failure;
      public void Dispose() => throw _failure;
   }
}
