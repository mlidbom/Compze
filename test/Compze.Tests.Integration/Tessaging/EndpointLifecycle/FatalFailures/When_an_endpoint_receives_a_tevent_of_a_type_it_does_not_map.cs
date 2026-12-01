using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Tests.Integration.Tessaging.TypeMappings;
using static Compze.Must.MustActions;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.FatalFailures;

///<summary>A tevent arrives whose type the endpoint doesn't map, matching one of its subscriptions through a supertype it<br/>
/// does map: what happens when the endpoint that owns a contract assembly runs a newer version of it, with a new tevent<br/>
/// type, before its subscribers have been upgraded. The endpoint can't handle the tevent and must not skip it, so that is a<br/>
/// fatal failure (<see cref="IEndpoint.Stopped"/>): the endpoint stops on its own, at once.</summary>
public class When_an_endpoint_receives_a_tevent_of_a_type_it_does_not_map : UniversalTestBase
{
   static readonly TimeSpan StoppingPatience = TimeSpan.FromSeconds(30);

   static DirectoryInfo TestDirectory => new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry"))._mutate(it => it.Create());
   readonly InterprocessEndpointRegistry _registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Guid.NewGuid().ToString(), TestDirectory);

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;
   readonly BestEffortEndpoint _publisher;

   public When_an_endpoint_receives_a_tevent_of_a_type_it_does_not_map()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry));
      _endpoint = _host.RegisterEndpoint(new SubscriberMappingOnlyTheCommonTestTypes());
      _publisher = _host.RegisterEndpoint(new PublisherMappingTheIntegrationTestTypes());
   }

   class SubscriberMappingOnlyTheCommonTestTypes : BestEffortEndpointDeclaration<SubscriberMappingOnlyTheCommonTestTypes>, IEndpointIdentity
   {
      public static string Name => "SubscriberMappingOnlyTheCommonTestTypes";
      public static EndpointId Id { get; } = new(Guid.Parse("5B9E2C71-3D48-4F06-A1E7-C86D04F2B935"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireCommonTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyBestEffortTevent _) => {});
   }

   class PublisherMappingTheIntegrationTestTypes : BestEffortEndpointDeclaration<PublisherMappingTheIntegrationTestTypes>, IEndpointIdentity
   {
      public static string Name => "PublisherMappingTheIntegrationTestTypes";
      public static EndpointId Id { get; } = new(Guid.Parse("E2A7F04C-91B6-4D3A-8C5F-17B3E69D20A4"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   protected override async Task InitializeAsyncInternal()
   {
      //Started one by one rather than through the host, which would stop the publisher too when the endpoint stops.
      await _endpoint.StartAsync();
      await _publisher.StartAsync();
      //A best-effort tevent published before the publisher has met the subscriber reaches no one, so the publisher publishes
      //until one arrives.
      var publishingDeadline = DateTime.UtcNow + StoppingPatience;
      while(!_endpoint.Stopped.IsCompleted && DateTime.UtcNow < publishingDeadline)
      {
         _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new BestEffortTeventOfTheIntegrationTests()));
         await Task.Delay(TimeSpan.FromMilliseconds(100));
      }
   }

   protected override async Task DisposeAsyncInternal()
   {
      //What stopped the endpoint is what disposing it throws.
      await InvokingAsync(async () => await _endpoint.DisposeAsync()).Must().ThrowAsync<AggregateException>();
      await _host.DisposeAsync();
      _registry.Dispose();
   }

   [PCT] public void the_endpoint_is_no_longer_running() => _endpoint.IsRunning.Must().BeFalse();

   [PCT] public void its_Stopped_task_has_faulted() => _endpoint.Stopped.Status.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_says_it_has_no_type_mapping_for_the_tevents_type() =>
      _endpoint.Stopped.Exception!.Flatten().InnerExceptions.Select(it => it.Message)
               .Must().Satisfy(messages => messages.Any(message => message.Contains("which it has no type mapping for, so it stops", StringComparison.Ordinal)));

   [PCT] public void the_fault_names_the_tevents_type_and_the_assembly_it_is_declared_in() =>
      _endpoint.Stopped.Exception!.Flatten().InnerExceptions.Select(it => it.Message)
               .Must().Satisfy(messages => messages.Any(message => message.Contains(typeof(BestEffortTeventOfTheIntegrationTests).FullName!, StringComparison.Ordinal)
                                                                  && message.Contains("Compze.Tests.Integration ", StringComparison.Ordinal)));

   [PCT] public void the_publisher_is_still_running() => _publisher.IsRunning.Must().BeTrue();
}
