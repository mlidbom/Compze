using Compze.Tests.Infrastructure.Matrix;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Validation.Exceptions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

public class Given_a_best_effort_endpoint : UniversalTestBase
{
   readonly TestingEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;
   FailedTessagesPage _failedTessages = null!;

   public Given_a_best_effort_endpoint()
   {
      _host = CurrentTestsEndpointHost.Create();
      _endpoint = _host.RegisterEndpoint(new Declaration());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      _failedTessages = await Administration.ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   ITessagingAdministration Administration => _endpoint.ServiceLocator.Resolve<ITessagingAdministration>();

   [PCT] public void its_administration_lists_no_failed_tessage() => _failedTessages.FailedTessages.Must().BeEmpty();
   [PCT] public void on_its_last_page() => _failedTessages.Next.Must().BeNull();

   [PCT] public async Task navigating_its_administration_within_a_transaction_fails() =>
      await InvokingAsync(async () =>
      {
         using var transaction = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
         await Administration.ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages);
      }).Must().ThrowAsync<TransactionPolicyViolationException>();

   [PCT] public async Task its_administration_navigator_refuses_null_tueries_and_tommands()
   {
      await InvokingAsync(() => Administration.ThisEndpoint.GetAsync<FailedTessagesPage>(null!)).Must().ThrowAsync<ArgumentNullException>();
      await InvokingAsync(() => Administration.ThisEndpoint.PostAsync(null!)).Must().ThrowAsync<ArgumentNullException>();
   }

   class Declaration : BestEffortEndpointDeclaration<Declaration>, IEndpointIdentity
   {
      public static string Name => "BestEffortEndpoint";
      public static EndpointId Id => new(Guid.Parse("6C1D4B2E-9F37-4A85-B0E2-7D53A91C8F46"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }
}
