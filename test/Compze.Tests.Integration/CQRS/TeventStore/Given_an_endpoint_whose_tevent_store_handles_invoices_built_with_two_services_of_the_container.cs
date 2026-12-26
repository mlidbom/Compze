using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Teventive.TeventStore.Typermedia;
using Compze.Tests.Common.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.TeventStore.Invoices;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>An endpoint that declares <see cref="Invoice"/>s to its tevent store with a registration of the container, together with the store's<br/>
/// typermedia handlers for them.</summary>
public class Given_an_endpoint_whose_tevent_store_handles_invoices_built_with_two_services_of_the_container : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixStoreEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly EntityId _customerId = EntityId.New();
   readonly EntityId _invoiceId = EntityId.New();

   protected Given_an_endpoint_whose_tevent_store_handles_invoices_built_with_two_services_of_the_container() => _endpoint = _host.RegisterEndpoint(new InvoicesEndpointDeclaration());

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   IScopeFactory ScopeFactory => _endpoint.ServiceLocator.Resolve<IScopeFactory>();

   public class after_a_unit_of_work_registers_a_user_and_issues_it_an_invoice_through_the_stores_typermedia_api : Given_an_endpoint_whose_tevent_store_handles_invoices_built_with_two_services_of_the_container
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            var navigator = unitOfWork.Resolve<ILocalTypermediaNavigatorSession>();
            navigator.Execute(new TeventStoreApi().Tommands.Create<User>()).Register("registered@example.com", "password", _customerId);
            navigator.Execute(new TeventStoreApi().Tommands.Create<Invoice>()).Issue(_invoiceId, _customerId, amount: 100);
         });
      }

      [PCT] public void the_invoice_the_api_gets_computes_its_amount_with_tax() => GetFromInvoice(it => it.AmountWithTax).Must().Be(125m);
      [PCT] public void the_invoice_the_api_gets_reads_its_customer() => GetFromInvoice(it => it.Customer.Email).Must().Be("registered@example.com");

      TResult GetFromInvoice<TResult>(Func<Invoice, TResult> read) =>
         ScopeFactory.ExecuteInIsolatedScope(scope => read(scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new TeventStoreApi().Tueries.Get<Invoice>(_invoiceId))));
   }

   class InvoicesEndpointDeclaration : ExactlyOnceEndpointDeclaration<InvoicesEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "InvoicesBuiltWithServices";
      public static EndpointId Id { get; } = new(Guid.Parse("6ea537ab-798f-4fcd-853e-e7071e55d0fd"));

      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireIntegrationTestTypeMappings()
                  .Register(Singleton.For<TaxRates>().CreatedBy(() => new TaxRates()));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.RegisterTeventStore()
                 .HandleTaggregate<User, IUserTevent>(dependencies => new User(dependencies))
                 .HandleTaggregate<Invoice, IInvoiceTevent>(Invoice.CreateRegistration());
   }
}
