using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Compze.Tessaging.IntegrationSpecifications.TypeMappings;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle.FatalFailures;

///<summary>An endpoint stops on a fatal failure (<see cref="IEndpoint.Stopped"/>) while its start (<see cref="IEndpoint.StartAsync"/>)<br/>
/// waits in initial discovery for a response from a nonresponding peer, with its address announced and its transport listening.<br/>
/// The fatal failure is a tevent arriving from a publisher, of a type the endpoint doesn't map. Nothing the start's caller did ended<br/>
/// the start.</summary>
public class When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery : UniversalTestBase
{
   static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);

   readonly TemporaryEndpointRegistry _announcementRegistry = new();
   readonly TemporaryEndpointRegistry _discoveryRegistry = new();
   readonly NonRespondingPeer _nonRespondingPeer = NonRespondingPeer.StartListeningOnMatrixTransport();
   readonly BestEffortEndpoint _subscriber;
   readonly BestEffortEndpoint _publisher;

   Exception _startupException = null!;
   TaskStatus _stopStatusAtStartupFailure;

   public When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery()
   {
      _subscriber = new CommonTypesOnlySubscriber().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                                         MatrixBestEffortEnvironment.WithAnnouncementAndDiscovery(_announcementRegistry.Registry,
                                                                                                                                                              _discoveryRegistry.Registry));
      _publisher = new IntegrationTypesPublisher().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                                       MatrixBestEffortEnvironment.WithDiscovery(_announcementRegistry.Registry));
   }

   class CommonTypesOnlySubscriber : BestEffortEndpointDeclaration<CommonTypesOnlySubscriber>, IEndpointIdentity
   {
      public static string Name => "CommonTypesOnlySubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("3E8B51C7-0F2D-4A96-B5E4-9D17C6A0F832"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyPriceTevent.Quoted _) => {});
   }

   class IntegrationTypesPublisher : BestEffortEndpointDeclaration<IntegrationTypesPublisher>, IEndpointIdentity
   {
      public static string Name => "IntegrationTypesPublisher";
      public static EndpointId Id { get; } = new(Guid.Parse("B07A2E94-6C13-4F58-8D21-E5F93A48C1D6"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   protected override async Task InitializeAsyncInternal()
   {
      _discoveryRegistry.Registry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _nonRespondingPeer.Address);
      await _publisher.StartAsync();
      var starting = _subscriber.StartAsync();
      using(var requestCancellation = new CancellationTokenSource(StartupTimeout)) await _nonRespondingPeer.AwaitRequestAsync(requestCancellation.Token);
      await PublishUntilStartupEndsAsync(starting);
      _startupException = (await InvokingAsync(() => starting).Must().ThrowAsync<Exception>()).Which;
      _stopStatusAtStartupFailure = _subscriber.Stopped.Status;
   }

   ///<summary>Publishes from the publisher a tevent of a type the subscriber doesn't map, until <paramref name="start"/>, the subscriber's,<br/>
   /// has ended: a best-effort tevent published before the publisher has discovered the subscriber reaches no one.</summary>
   async Task PublishUntilStartupEndsAsync(Task start)
   {
      var publishingDeadline = DateTime.UtcNow + StartupTimeout;
      while(!start.IsCompleted && DateTime.UtcNow < publishingDeadline)
      {
         _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new IntegrationBestEffortTevent()));
         await Task.Delay(TimeSpan.FromMilliseconds(100));
      }
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _subscriber.DisposeAsync();
      await _publisher.DisposeAsync();
      await _nonRespondingPeer.DisposeAsync();
      _discoveryRegistry.Dispose();
      _announcementRegistry.Dispose();
   }

   [PCT] public void the_start_fails_with_no_OperationCanceledException() =>
      _startupException.GetType().Must().Satisfy(it => !it.IsAssignableTo(typeof(OperationCanceledException)));

   [PCT] public void the_start_fails_once_the_endpoint_has_stopped_with_its_Stopped_task_faulted() =>
      _stopStatusAtStartupFailure.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_failure_says_a_fatal_failure_of_the_endpoint_ended_its_start_naming_the_endpoint() =>
      _startupException.Message.Must().Satisfy(it => it.Contains($"The start of endpoint '{CommonTypesOnlySubscriber.Name}'", StringComparison.Ordinal)
                                                   && it.Contains("was ended by a fatal failure of the endpoint", StringComparison.Ordinal));

   [PCT] public void its_inner_exception_is_what_the_endpoints_Stopped_task_faults_with() =>
      new { StartupInnerMessage = _startupException.InnerException?.Message, StopFailureMessage = _subscriber.Stopped.Exception?.InnerException?.Message }
        .Must().Satisfy(it => it.StartupInnerMessage != null && it.StartupInnerMessage == it.StopFailureMessage);

   [PCT] public void its_inner_exception_says_the_endpoint_has_no_type_mapping_for_the_tevents_type() =>
      (_startupException.InnerException?.Message).Must().Satisfy(it => it != null && it.Contains("which it has no type mapping for, so it stops", StringComparison.Ordinal));
}
