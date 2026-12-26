using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.TeventStore.Invoices;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>A tevent store persisting users, and <see cref="Invoice"/>s, a class declared with a registration of the container whose factory takes two<br/>
/// singleton services: the store builds every invoice through the container.</summary>
public class Given_a_tevent_store_persisting_invoices_built_with_two_services_of_the_container : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _customerId = EntityId.New();
   readonly EntityId _invoiceId = EntityId.New();

   public Given_a_tevent_store_persisting_invoices_built_with_two_services_of_the_container() =>
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             configureContainer: registrar => registrar.Register(Singleton.For<TaxRates>().CreatedBy(() => new TaxRates())),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new User(dependencies)).Taggregate(Invoice.CreateRegistration()));

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   ITaggregateStoreReader Reader => _container.RootResolver.Resolve<ITaggregateStoreReader>();

   ITeventStoreReader TeventStoreReader => _container.RootResolver.Resolve<ITeventStoreReader>();

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.TaggregateStoreUpdater()));

   TResult InUnitOfWork<TResult>(Func<ITaggregateStoreUpdater, TResult> work) => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.TaggregateStoreUpdater()));

   bool HasContainerTaxRates(Invoice invoice) => ReferenceEquals(invoice.TaxRates, _container.RootResolver.Resolve<TaxRates>());

   [PCT] public void the_taggregate_instantiator_builds_an_invoice_with_the_containers_tax_rates() =>
      HasContainerTaxRates(_container.RootResolver.Resolve<ITaggregateInstantiator>().Create<Invoice>()).Must().BeTrue();

   public class after_a_unit_of_work_registers_a_user_and_issues_it_an_invoice : Given_a_tevent_store_persisting_invoices_built_with_two_services_of_the_container
   {
      readonly Invoice _issued;
      readonly string _customerEmailInUnitOfWork;

      public after_a_unit_of_work_registers_a_user_and_issues_it_an_invoice() =>
         (_issued, _customerEmailInUnitOfWork) = InUnitOfWork(taggregates =>
         {
            User.Register(taggregates, "registered@example.com", "password", _customerId);
            var invoice = taggregates.Create<Invoice>();
            invoice.Issue(_invoiceId, _customerId, amount: 100);
            return (invoice, invoice.Customer.Email);
         });

      [PCT] public void the_invoice_the_unit_of_work_created_was_built_with_the_containers_tax_rates() => HasContainerTaxRates(_issued).Must().BeTrue();
      [PCT] public void inside_the_unit_of_work_the_invoice_read_its_customer() => _customerEmailInUnitOfWork.Must().Be("registered@example.com");
      [PCT] public void the_invoice_the_reader_gets_was_built_with_the_containers_tax_rates() => HasContainerTaxRates(Reader.Get<Invoice>(_invoiceId)).Must().BeTrue();
      [PCT] public void the_invoice_the_reader_gets_computes_its_amount_with_tax() => Reader.Get<Invoice>(_invoiceId).AmountWithTax.Must().Be(125m);
      [PCT] public void the_invoice_the_reader_gets_reads_its_customer() => Reader.Get<Invoice>(_invoiceId).Customer.Email.Must().Be("registered@example.com");

      public class and_a_second_unit_of_work_corrects_the_invoices_amount : after_a_unit_of_work_registers_a_user_and_issues_it_an_invoice
      {
         readonly Invoice _corrected;

         public and_a_second_unit_of_work_corrects_the_invoices_amount() =>
            _corrected = InUnitOfWork(taggregates =>
            {
               var invoice = taggregates.GetForUpdate<Invoice>(_invoiceId);
               invoice.CorrectAmount(200);
               return invoice;
            });

         [PCT] public void the_invoice_the_unit_of_work_got_for_update_was_built_with_the_containers_tax_rates() => HasContainerTaxRates(_corrected).Must().BeTrue();
         [PCT] public void the_reader_gets_the_correction() => Reader.Get<Invoice>(_invoiceId).AmountWithTax.Must().Be(250m);
         [PCT] public void the_invoices_first_version_was_built_with_the_containers_tax_rates() => HasContainerTaxRates(TeventStoreReader.GetReadOnlyCopyOfVersion<Invoice>(_invoiceId, 1)).Must().BeTrue();
         [PCT] public void the_invoices_first_version_computes_its_amount_with_tax_before_the_correction() => TeventStoreReader.GetReadOnlyCopyOfVersion<Invoice>(_invoiceId, 1).AmountWithTax.Must().Be(125m);
      }

      public class and_a_second_unit_of_work_changes_the_users_email_after_the_reader_gets_the_invoice : after_a_unit_of_work_registers_a_user_and_issues_it_an_invoice
      {
         readonly Invoice _readBeforeTheChange;

         public and_a_second_unit_of_work_changes_the_users_email_after_the_reader_gets_the_invoice()
         {
            _readBeforeTheChange = Reader.Get<Invoice>(_invoiceId);
            InUnitOfWork(taggregates => taggregates.GetForUpdate<User>(_customerId).ChangeEmail("changed@example.com"));
         }

         [PCT] public void the_customer_of_the_invoice_the_reader_got_before_has_the_new_email() => _readBeforeTheChange.Customer.Email.Must().Be("changed@example.com");
      }
   }
}
