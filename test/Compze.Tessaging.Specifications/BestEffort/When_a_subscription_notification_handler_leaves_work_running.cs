using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>The Subscriber's handler for delivery starting from the Publisher starts work, and returns without waiting for it, as an<br/>
/// application does that starts its monitors there. The work runs one unit of work after another in the Subscriber's container. The<br/>
/// first is under way until the specification lets it end.</summary>
///<remarks>.NET keeps a <see cref="TransactionScope"/> that has ended as the ambient one of what started inside it, if another scope inside<br/>
/// it ends later. Reading the ambient transaction then throws, which beginning a unit of work does.</remarks>
public class When_a_subscription_notification_handler_leaves_work_running : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
   const string BuildersAsyncLocalValue = "set by what builds the endpoint";
   static readonly AsyncLocal<string?> BuildersAsyncLocal = new();

   readonly TaskCompletionSource _firstUnitOfWorkStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _firstUnitOfWorkCanEnd = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TestingEndpointHost _host;
   readonly BestEffortEndpoint _subscriber;
   Task _work = Task.CompletedTask;
   string? _asyncLocalInHandler;
   Transaction? _transactionInHandler;

   public When_a_subscription_notification_handler_leaves_work_running()
   {
      _host = MatrixEndpointHost.Create();
      _host.RegisterEndpoint(new PublisherDeclaration());
      BuildersAsyncLocal.Value = BuildersAsyncLocalValue;
      _subscriber = _host.RegisterEndpoint(new SubscriberDeclaration(this));
      BuildersAsyncLocal.Value = null;
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _firstUnitOfWorkStarted.Task.WaitAsync(TestTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _firstUnitOfWorkCanEnd.TrySetResult();
      await _host.DisposeAsync();
   }

   [PCT] public void the_handler_runs_outside_any_transaction() => _transactionInHandler.Must().BeNull();

   [PCT] public void the_handler_sees_the_async_local_values_of_what_built_the_endpoint() => _asyncLocalInHandler.Must().Be(BuildersAsyncLocalValue);

   public class and_the_endpoint_stops_while_the_work_runs_a_unit_of_work : When_a_subscription_notification_handler_leaves_work_running
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _subscriber.StopAsync();
         _firstUnitOfWorkCanEnd.SetResult();
      }

      [PCT] public async Task the_work_can_run_another_unit_of_work_before_the_endpoint_is_disposed() => await _work.WaitAsync(TestTimeout);
   }

   Task HandleDeliveryStarted()
   {
      _asyncLocalInHandler = BuildersAsyncLocal.Value;
      _transactionInHandler = Transaction.Current;
      _work = RunWorkAsync();
      return Task.CompletedTask;
   }

   async Task RunWorkAsync()
   {
      var unitsOfWork = _subscriber.ServiceLocator.Resolve<IScopeFactory>();
      await unitsOfWork.ExecuteUnitOfWorkAsync(async _ =>
      {
         _firstUnitOfWorkStarted.TrySetResult();
         await _firstUnitOfWorkCanEnd.Task;
      });
      await unitsOfWork.ExecuteUnitOfWorkAsync(_ => Task.CompletedTask);
   }

   sealed class PublisherDeclaration : BestEffortEndpointDeclaration<PublisherDeclaration>, IEndpointIdentity
   {
      public static string Name => "Publisher";
      public static EndpointId Id { get; } = new(Guid.Parse("0D8B7E53-16A4-4F29-9C3D-E5A1F27B6048"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   sealed class SubscriberDeclaration(When_a_subscription_notification_handler_leaves_work_running specification) : BestEffortEndpointDeclaration<SubscriberDeclaration>, IEndpointIdentity
   {
      readonly When_a_subscription_notification_handler_leaves_work_running _specification = specification;

      public static string Name => "Subscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("F36C2A90-5B71-4D8E-A04F-81D9C67E3B25"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle.ForTevent((ICountTevent.Published _) => {});

      protected override void Declare(BestEffortEndpointBuilder endpoint) =>
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(PublisherDeclaration.Id, (_, _) => _specification.HandleDeliveryStarted());
   }
}
