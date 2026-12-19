using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Tests.Integration.Tessaging.TypeMappings;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.FatalFailures;

///<summary>An endpoint stops on a fatal failure (<see cref="IEndpoint.Stopped"/>) while its start (<see cref="IEndpoint.StartAsync"/>)<br/>
/// waits in initial discovery for the answer of a peer that never answers, with its address announced and its transport listening.<br/>
/// The fatal failure is a tevent arriving from a publisher, of a type the endpoint doesn't map. Nothing the start's caller did ended<br/>
/// the start.</summary>
public class When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly EndpointRegistryInATemporaryDirectory _registryTheSubscriberAnnouncesItselfTo = new();
   readonly EndpointRegistryInATemporaryDirectory _registryTheSubscriberDiscoversThrough = new();
   readonly PeerWithholdingItsAnswer _peerWithholdingItsAnswer = PeerWithholdingItsAnswer.ListeningOnTheCurrentTestsTransport();
   readonly BestEffortEndpoint _subscriber;
   readonly BestEffortEndpoint _publisher;

   Exception _whatTheStartThrew = null!;
   TaskStatus _theSubscribersStoppedTaskWhenTheStartThrew;

   public When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery()
   {
      _subscriber = new SubscriberMappingOnlyTheCommonTestTypes().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                                         CurrentTestsBestEffortEnvironment.AnnouncingItsAddressToAndDiscoveringEndpointsThrough(_registryTheSubscriberAnnouncesItselfTo.Registry,
                                                                                                                                                              _registryTheSubscriberDiscoversThrough.Registry));
      _publisher = new PublisherMappingTheIntegrationTestTypes().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                                       CurrentTestsBestEffortEnvironment.DiscoveringEndpointsThrough(_registryTheSubscriberAnnouncesItselfTo.Registry));
   }

   class SubscriberMappingOnlyTheCommonTestTypes : BestEffortEndpointDeclaration<SubscriberMappingOnlyTheCommonTestTypes>, IEndpointIdentity
   {
      public static string Name => "SubscriberMappingOnlyTheCommonTestTypes";
      public static EndpointId Id { get; } = new(Guid.Parse("3E8B51C7-0F2D-4A96-B5E4-9D17C6A0F832"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireCommonTestTypeMappings();

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyPriceTevent.Quoted _) => {});
   }

   class PublisherMappingTheIntegrationTestTypes : BestEffortEndpointDeclaration<PublisherMappingTheIntegrationTestTypes>, IEndpointIdentity
   {
      public static string Name => "PublisherMappingTheIntegrationTestTypes";
      public static EndpointId Id { get; } = new(Guid.Parse("B07A2E94-6C13-4F58-8D21-E5F93A48C1D6"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   protected override async Task InitializeAsyncInternal()
   {
      _registryTheSubscriberDiscoversThrough.Registry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _peerWithholdingItsAnswer.Address);
      await _publisher.StartAsync();
      var starting = _subscriber.StartAsync();
      using(var patience = new CancellationTokenSource(Patience)) await _peerWithholdingItsAnswer.AwaitARequestAsync(patience.Token);
      await PublishUntilEndedAsync(starting);
      _whatTheStartThrew = (await InvokingAsync(() => starting).Must().ThrowAsync<Exception>()).Which;
      _theSubscribersStoppedTaskWhenTheStartThrew = _subscriber.Stopped.Status;
   }

   ///<summary>Publishes from the publisher a tevent of a type the subscriber doesn't map, until <paramref name="start"/>, the subscriber's,<br/>
   /// has ended: a best-effort tevent published before the publisher has met the subscriber reaches no one.</summary>
   async Task PublishUntilEndedAsync(Task start)
   {
      var publishingDeadline = DateTime.UtcNow + Patience;
      while(!start.IsCompleted && DateTime.UtcNow < publishingDeadline)
      {
         _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new BestEffortTeventOfTheIntegrationTests()));
         await Task.Delay(TimeSpan.FromMilliseconds(100));
      }
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _subscriber.DisposeAsync();
      await _publisher.DisposeAsync();
      await _peerWithholdingItsAnswer.DisposeAsync();
      _registryTheSubscriberDiscoversThrough.Dispose();
      _registryTheSubscriberAnnouncesItselfTo.Dispose();
   }

   [PCT] public void the_start_fails_with_no_OperationCanceledException() =>
      _whatTheStartThrew.GetType().Must().Satisfy(it => !it.IsAssignableTo(typeof(OperationCanceledException)));

   [PCT] public void the_start_fails_once_the_endpoint_has_stopped_with_its_Stopped_task_faulted() =>
      _theSubscribersStoppedTaskWhenTheStartThrew.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_failure_says_a_fatal_failure_of_the_endpoint_ended_its_start_naming_the_endpoint() =>
      _whatTheStartThrew.Message.Must().Satisfy(it => it.Contains($"The start of endpoint '{SubscriberMappingOnlyTheCommonTestTypes.Name}'", StringComparison.Ordinal)
                                                   && it.Contains("was ended by a fatal failure of the endpoint", StringComparison.Ordinal));

   [PCT] public void its_inner_exception_is_what_the_endpoints_Stopped_task_faults_with() =>
      new { InnerExceptionOfTheStartsFailure = _whatTheStartThrew.InnerException?.Message, WhatStoppedFaultsWith = _subscriber.Stopped.Exception?.InnerException?.Message }
        .Must().Satisfy(it => it.InnerExceptionOfTheStartsFailure != null && it.InnerExceptionOfTheStartsFailure == it.WhatStoppedFaultsWith);

   [PCT] public void its_inner_exception_says_the_endpoint_has_no_type_mapping_for_the_tevents_type() =>
      (_whatTheStartThrew.InnerException?.Message).Must().Satisfy(it => it != null && it.Contains("which it has no type mapping for, so it stops", StringComparison.Ordinal));
}
