using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Compze.Tessaging.IntegrationSpecifications.TypeMappings;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tessaging.Tests.Infrastructure;
using Compze.Tests.Infrastructure.SystemBX;
using Compze.UnitOfWork;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle.FatalFailures;

///<summary>An endpoint of a host stops on a fatal failure: the host stops its other endpoints, and its<br/>
/// <see cref="IEndpointHost.Stopped"/> faults with the failure. The fatal failure is a tevent arriving from a publisher in a<br/>
/// host of its own, of a type the endpoint doesn't map.</summary>
public class When_an_endpoint_of_a_host_stops_on_a_fatal_failure : UniversalTestBase
{
   static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(30);

   readonly TemporaryEndpointRegistry _registry = new();

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _otherEndpoint;
   readonly IEndpointHost _publisherHost;
   readonly BestEffortEndpoint _publisher;

   public When_an_endpoint_of_a_host_stops_on_a_fatal_failure()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             MatrixBestEffortEnvironment.WithRegistryParticipation(_registry.Registry));
      _host.RegisterEndpoint(new CommonTypesOnlySubscriber());
      _otherEndpoint = _host.RegisterEndpoint(new OtherHostedEndpoint());

      _publisherHost = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                       MatrixBestEffortEnvironment.WithRegistryParticipation(_registry.Registry));
      _publisher = _publisherHost.RegisterEndpoint(new IntegrationTypesPublisher());
   }

   class CommonTypesOnlySubscriber : BestEffortEndpointDeclaration<CommonTypesOnlySubscriber>, IEndpointIdentity
   {
      public static string Name => "CommonTypesOnlySubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("8C3F1A92-6E07-4B5D-9F28-D41B7E05C6A3"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyPriceTevent.Quoted _) => {});
   }

   class OtherHostedEndpoint : BestEffortEndpointDeclaration<OtherHostedEndpoint>, IEndpointIdentity
   {
      public static string Name => "OtherHostedEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("1F6D93B4-0A2C-4E85-B7C1-5E9A28F3D047"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   class IntegrationTypesPublisher : BestEffortEndpointDeclaration<IntegrationTypesPublisher>, IEndpointIdentity
   {
      public static string Name => "IntegrationTypesPublisher";
      public static EndpointId Id { get; } = new(Guid.Parse("47B0E5D8-C3A1-4F96-8D2E-A6F17B90C25E"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _publisherHost.StartAsync();
      //A best-effort tevent published before the publisher has discovered the subscriber reaches no one, so the publisher publishes
      //until one arrives.
      var publishingDeadline = DateTime.UtcNow + StopTimeout;
      while(!_host.Stopped.IsCompleted && DateTime.UtcNow < publishingDeadline)
      {
         _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new IntegrationBestEffortTevent()));
         await Task.Delay(TimeSpan.FromMilliseconds(100));
      }
      await _host.Stopped.AwaitCompletionWithinAsync(StopTimeout);
      _hostDisposalException = await _host.DisposeAndCaptureFailureAsync();
   }

   Exception? _hostDisposalException;

   protected override async Task DisposeAsyncInternal()
   {
      await _publisherHost.DisposeAsync();
      _registry.Dispose();
   }

   [PCT] public void the_host_has_stopped_its_other_endpoint() => _otherEndpoint.IsRunning.Must().BeFalse();

   [PCT] public void the_hosts_Stopped_task_has_faulted() => _host.Stopped.Status.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_holds_the_endpoints_fatal_failure() =>
      _host.Stopped.Exception!.Flatten().InnerExceptions.Select(it => it.Message)
           .Must().Satisfy(messages => messages.Any(message => message.Contains("which it has no type mapping for, so it stops", StringComparison.Ordinal)));

   [PCT] public void disposing_the_host_does_not_throw_the_failure_its_Stopped_task_reported() => (_hostDisposalException?.ToString()).Must().BeNull();
}
