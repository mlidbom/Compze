using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>A host whose endpoint's stop fails retracting its address, because the <see cref="InterprocessEndpointRegistry"/> it<br/>
/// announced its address to was disposed meanwhile. The host's disposal throws what the endpoint's stop failed on only when<br/>
/// the host's disposal stopped the endpoint.</summary>
public class Given_a_host_whose_endpoints_stop_fails_retracting_its_address : UniversalTestBase
{
   private protected IEndpointHost? Host;
   private protected BestEffortEndpoint FailingEndpoint = null!;
   private protected Exception RetractionFailure = null!;
   private protected Exception? DisposalFailure;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      using var registry = new EndpointRegistryInATemporaryDirectory();
      Host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                            CurrentTestsBestEffortEnvironment.AnnouncingItsAddressTo(registry.Registry));
      FailingEndpoint = Host.RegisterEndpoint(new AnnouncingEndpoint());
      await Host.StartAsync();
   }

   ///<summary>What the endpoint's <see cref="IEndpoint.Stopped"/> task faulted with, once the endpoint has stopped.</summary>
   private protected async Task<Exception> WhatTheEndpointsStoppedTaskFaultedWithAsync() =>
      (await InvokingAsync(() => FailingEndpoint.Stopped).Must().ThrowAsync<ObjectDisposedException>()).Which;

   protected override async Task DisposeAsyncInternal()
   {
      if(Host != null) await Host.DisposeAsync(); //Only when the specification failed before its disposal: a second disposal does nothing.
      await base.DisposeAsyncInternal();
   }

   public class when_the_host_is_disposed : Given_a_host_whose_endpoints_stop_fails_retracting_its_address
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         DisposalFailure = await Host!.DisposeReturningWhatItThrowsAsync();
         RetractionFailure = await WhatTheEndpointsStoppedTaskFaultedWithAsync();
      }

      [PCT] public void the_hosts_disposal_throws_the_retraction_failure_the_endpoints_stop_ended_on() =>
         DisposalFailure.Must().Satisfy(it => it is AggregateException aggregate && aggregate.Flatten().InnerExceptions.SequenceEqual([RetractionFailure]));
   }

   public class when_the_endpoint_is_stopped_then_the_host_is_disposed : Given_a_host_whose_endpoints_stop_fails_retracting_its_address
   {
      Exception _stopFailure = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _stopFailure = (await InvokingAsync(() => FailingEndpoint.StopAsync()).Must().ThrowAsync<Exception>()).Which;
         DisposalFailure = await Host!.DisposeReturningWhatItThrowsAsync();
         RetractionFailure = await WhatTheEndpointsStoppedTaskFaultedWithAsync();
      }

      [PCT] public void the_endpoints_stop_throws_the_retraction_failure() => _stopFailure.Must().Be(RetractionFailure);

      [PCT] public void the_hosts_disposal_throws_nothing() => (DisposalFailure?.ToString()).Must().BeNull();
   }

   sealed class AnnouncingEndpoint : BestEffortEndpointDeclaration<AnnouncingEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(AnnouncingEndpoint);
      public static EndpointId Id { get; } = new(Guid.Parse("b6e1f0c4-37a2-4d58-9c1e-5f08a2d4e7b3"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }
}
