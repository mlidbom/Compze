using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Tests.Infrastructure.Matrix;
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
using Compze.Tests.Infrastructure.Hosting;
using Compze.UnitOfWork;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.FatalFailures;

///<summary>An endpoint of a host stops on a fatal failure: the host stops its other endpoints, and its<br/>
/// <see cref="IEndpointHost.Stopped"/> faults with the failure. The fatal failure is a tevent arriving from a publisher in a<br/>
/// host of its own, of a type the endpoint doesn't map.</summary>
public class When_an_endpoint_of_a_host_stops_on_a_fatal_failure : UniversalTestBase
{
   static readonly TimeSpan StoppingPatience = TimeSpan.FromSeconds(30);

   readonly EndpointRegistryInATemporaryDirectory _registry = new();

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _otherEndpointOfTheHost;
   readonly IEndpointHost _publishersHost;
   readonly BestEffortEndpoint _publisher;

   public When_an_endpoint_of_a_host_stops_on_a_fatal_failure()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry.Registry));
      _host.RegisterEndpoint(new SubscriberMappingOnlyTheCommonTestTypes());
      _otherEndpointOfTheHost = _host.RegisterEndpoint(new OtherEndpointOfTheHost());

      _publishersHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                       CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry.Registry));
      _publisher = _publishersHost.RegisterEndpoint(new PublisherMappingTheIntegrationTestTypes());
   }

   class SubscriberMappingOnlyTheCommonTestTypes : BestEffortEndpointDeclaration<SubscriberMappingOnlyTheCommonTestTypes>, IEndpointIdentity
   {
      public static string Name => "SubscriberMappingOnlyTheCommonTestTypes";
      public static EndpointId Id { get; } = new(Guid.Parse("8C3F1A92-6E07-4B5D-9F28-D41B7E05C6A3"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireCommonTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyPriceTevent.Quoted _) => {});
   }

   class OtherEndpointOfTheHost : BestEffortEndpointDeclaration<OtherEndpointOfTheHost>, IEndpointIdentity
   {
      public static string Name => "OtherEndpointOfTheHost";
      public static EndpointId Id { get; } = new(Guid.Parse("1F6D93B4-0A2C-4E85-B7C1-5E9A28F3D047"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   class PublisherMappingTheIntegrationTestTypes : BestEffortEndpointDeclaration<PublisherMappingTheIntegrationTestTypes>, IEndpointIdentity
   {
      public static string Name => "PublisherMappingTheIntegrationTestTypes";
      public static EndpointId Id { get; } = new(Guid.Parse("47B0E5D8-C3A1-4F96-8D2E-A6F17B90C25E"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _publishersHost.StartAsync();
      //A best-effort tevent published before the publisher has met the subscriber reaches no one, so the publisher publishes
      //until one arrives.
      var publishingDeadline = DateTime.UtcNow + StoppingPatience;
      while(!_host.Stopped.IsCompleted && DateTime.UtcNow < publishingDeadline)
      {
         _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new BestEffortTeventOfTheIntegrationTests()));
         await Task.Delay(TimeSpan.FromMilliseconds(100));
      }
      await _host.Stopped.AwaitCompletionWithinAsync(StoppingPatience);
      _whatDisposingTheHostThrew = await _host.DisposeReturningWhatItThrowsAsync();
   }

   Exception? _whatDisposingTheHostThrew;

   protected override async Task DisposeAsyncInternal()
   {
      await _publishersHost.DisposeAsync();
      _registry.Dispose();
   }

   [PCT] public void the_host_has_stopped_its_other_endpoint() => _otherEndpointOfTheHost.IsRunning.Must().BeFalse();

   [PCT] public void the_hosts_Stopped_task_has_faulted() => _host.Stopped.Status.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_holds_the_endpoints_fatal_failure() =>
      _host.Stopped.Exception!.Flatten().InnerExceptions.Select(it => it.Message)
           .Must().Satisfy(messages => messages.Any(message => message.Contains("which it has no type mapping for, so it stops", StringComparison.Ordinal)));

   [PCT] public void disposing_the_host_does_not_throw_the_failure_its_Stopped_task_reported() => (_whatDisposingTheHostThrew?.ToString()).Must().BeNull();
}
