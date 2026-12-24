using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>The Subscriber's handler for delivery starting from the Publisher runs until the Subscriber's stop cancels its token, and then fails with<br/>
/// an exception of its own rather than the cancellation, as a handler does whose call to another endpoint ends because of the stop.</summary>
public class When_a_subscription_notification_handler_fails_as_its_endpoint_stops : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly SubscriberDeclaration _subscriberDeclaration = new();
   readonly BestEffortEndpoint _subscriber;

   public When_a_subscription_notification_handler_fails_as_its_endpoint_stops()
   {
      _host.RegisterEndpoint(new PublisherDeclaration());
      _subscriber = _host.RegisterEndpoint(_subscriberDeclaration);
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _subscriberDeclaration.HandlerBegun.Task.WaitAsync(TestTimeout);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task the_stop_succeeds() => await CompzeLogger.SuppressLoggingWhileRunningAsync(async () =>
   {
      await _subscriber.StopAsync().WaitAsync(TestTimeout);
      _subscriber.Stopped.IsCompletedSuccessfully.Must().BeTrue();
   });

   sealed class PublisherDeclaration : BestEffortEndpointDeclaration<PublisherDeclaration>, IEndpointIdentity
   {
      public static string Name => "PublisherOfFailingSubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("d1a40b7c-85e2-4f39-96c8-2b7e5f03a9d4"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   sealed class SubscriberDeclaration : BestEffortEndpointDeclaration<SubscriberDeclaration>, IEndpointIdentity
   {
      public static string Name => "FailingSubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("3c97e6f8-0b1d-4a52-8e74-f9d60c2b51a3"));

      internal TaskCompletionSource HandlerBegun { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void Declare(BestEffortEndpointBuilder endpoint) =>
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(PublisherDeclaration.Id, async (_, stopping) =>
         {
            HandlerBegun.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw new InvalidOperationException("The handler failed as its endpoint stopped.");
         });
   }
}
