using System.Transactions;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

///<summary>Starting an endpoint can't take part in a transaction: a start inside one is rejected before anything has started, and the<br/>
/// same endpoint, or host, can then be started outside it.</summary>
public abstract class When_an_endpoint_is_started_inside_a_transaction : EndpointStartSpecification
{
   static async Task<Exception> GetRejectionOfStartInsideTransactionAsync(Func<Task> start)
   {
      using var transaction = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
      return (await InvokingAsync(start).Must().ThrowAsync<InvalidOperationException>()).Which;
   }

   public abstract class without_a_host : When_an_endpoint_is_started_inside_a_transaction
   {
      Endpoint _endpoint = null!;
      Exception _rejection = null!;

      protected abstract Endpoint CreateEndpoint();

      protected override async Task InitializeAsyncInternal()
      {
         _endpoint = CreateEndpoint();
         _rejection = await GetRejectionOfStartInsideTransactionAsync(() => _endpoint.StartAsync());
      }

      protected override async Task DisposeAsyncInternal()
      {
         await _endpoint.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      void AssertRejectionSaysToStartOutsideTheTransaction(string endpointName) =>
         _rejection.Message.Must().Contain($"Endpoint '{endpointName}'").Contain("inside a transaction").Contain("Start it outside the transaction");

      void AssertNothingHasStarted()
      {
         _endpoint.IsRunning.Must().BeFalse();
         _endpoint.Address.Must().BeNull();
         AnnouncedAddresses.Must().BeEmpty();
      }

      async Task AssertStartsOutsideTheTransactionAsync()
      {
         await _endpoint.StartAsync();
         _endpoint.IsRunning.Must().BeTrue();
      }

      public class and_is_an_exactly_once_endpoint : without_a_host
      {
         protected override Endpoint CreateEndpoint() => CreateAnnouncer();

         [PCT] public void the_start_is_rejected_saying_to_start_it_outside_the_transaction() => AssertRejectionSaysToStartOutsideTheTransaction("Announcer");
         [PCT] public void nothing_has_started() => AssertNothingHasStarted();
         [PCT] public async Task it_starts_afterwards_outside_the_transaction() => await AssertStartsOutsideTheTransactionAsync();

         ///<summary>The process lock admits one instance at a time, so the rejected start hasn't claimed it.</summary>
         [PCT] public async Task another_instance_of_it_can_start() => await CreateAnnouncer().StartAsync();
      }

      public class and_is_a_best_effort_endpoint : without_a_host
      {
         protected override Endpoint CreateEndpoint() => new BestEffortDeclaration().Build(RootContainer.CreateCloneContainerBuilder(), AnnouncerEnvironment);

         [PCT] public void the_start_is_rejected_saying_to_start_it_outside_the_transaction() => AssertRejectionSaysToStartOutsideTheTransaction(BestEffortDeclaration.Name);
         [PCT] public void nothing_has_started() => AssertNothingHasStarted();
         [PCT] public async Task it_starts_afterwards_outside_the_transaction() => await AssertStartsOutsideTheTransactionAsync();
      }
   }

   public class by_its_host : When_an_endpoint_is_started_inside_a_transaction
   {
      TestingEndpointHost _host = null!;
      Exception _rejection = null!;

      protected override async Task InitializeAsyncInternal()
      {
         _host = MatrixEndpointHost.Create(RootContainer);
         _host.RegisterEndpoint(new BestEffortDeclaration());
         _host.RegisterEndpoint(new Announcer());
         _rejection = await GetRejectionOfStartInsideTransactionAsync(() => _host.StartAsync());
      }

      protected override async Task DisposeAsyncInternal()
      {
         await _host.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      [PCT] public void the_hosts_start_is_rejected_saying_to_start_it_outside_the_transaction() =>
         _rejection.Message.Must().Contain("host").Contain("inside a transaction").Contain("Start it outside the transaction");

      [PCT] public void none_of_its_endpoints_has_started() => _host.Endpoints.Any(it => it.IsRunning).Must().BeFalse();

      [PCT] public async Task it_starts_afterwards_outside_the_transaction()
      {
         await _host.StartAsync();
         _host.Endpoints.All(it => it.IsRunning).Must().BeTrue();
      }
   }

   sealed class BestEffortDeclaration : BestEffortEndpointDeclaration<BestEffortDeclaration>, IEndpointIdentity
   {
      public static string Name => "BestEffortAnnouncer";
      public static EndpointId Id { get; } = new(Guid.Parse("6A9D3F17-E2B8-4C50-8F61-0D74B5A3C92E"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }
}
