using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Tests.Integration.CQRS.TeventStore.Invoices;

///<summary>A taggregate whose constructor takes two services of the container: the <see cref="TaxRates"/>, and the<br/>
/// <see cref="ITaggregateStoreReader"/>, through which it reads another taggregate, its <see cref="Customer"/>.</summary>
sealed class Invoice : Taggregate<Invoice, IInvoiceTevent, InvoiceTevent, IInvoiceTevent<IInvoiceTevent>, InvoiceTevent<InvoiceTevent>>
{
   static readonly TeventRouting<Invoice, IInvoiceTevent> Appliers = DeclareAppliers(it => it
     .For<IInvoiceTevent.IIssued>(static (invoice, tevent) =>
      {
         invoice._customer = invoice._taggregates.GetReference<User>(tevent.CustomerId);
         invoice.Amount = tevent.Amount;
      })
     .For<IInvoiceTevent.IAmountCorrected>(static (invoice, tevent) => invoice.Amount = tevent.Amount));

   protected override TeventRouting TeventAppliers => Appliers;

   ///<summary>A registration to declare the class to a taggregate store with.</summary>
   internal static ComponentRegistration<Invoice> CreateRegistration() =>
      TrackedTransient.For<Invoice>().CreatedBy((TaggregateDependencies dependencies, TaxRates taxRates, ITaggregateStoreReader taggregates) => new Invoice(dependencies, taxRates, taggregates));

   readonly ITaggregateStoreReader _taggregates;
   ITaggregateReference<User> _customer = null!;

   Invoice(TaggregateDependencies dependencies, TaxRates taxRates, ITaggregateStoreReader taggregates) : base(dependencies)
   {
      TaxRates = taxRates;
      _taggregates = taggregates;
   }

   internal TaxRates TaxRates { get; }
   internal decimal Amount { get; private set; }
   internal decimal AmountWithTax => TaxRates.AddTax(Amount);
   internal User Customer => _customer.Current;

   internal void Issue(EntityId id, EntityId customerId, decimal amount) => Publish(new InvoiceTevent.Issued(id, customerId, amount));

   internal void CorrectAmount(decimal amount) => Publish(new InvoiceTevent.AmountCorrected(amount));
}
