using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.CQRS.TeventStore.Invoices;

abstract class InvoiceTevent : TaggregateTeventWithIdentity, IInvoiceTevent
{
   protected InvoiceTevent() {}
   protected InvoiceTevent(EntityId invoiceId) : base(invoiceId) {}

   internal class Issued(EntityId invoiceId, EntityId customerId, decimal amount) : InvoiceTevent(invoiceId), IInvoiceTevent.IIssued
   {
      public EntityId CustomerId { get; } = customerId;
      public decimal Amount { get; } = amount;
   }

   internal class AmountCorrected(decimal amount) : InvoiceTevent, IInvoiceTevent.IAmountCorrected
   {
      public decimal Amount { get; } = amount;
   }
}

class InvoiceTevent<TTevent>(TTevent tevent) : TaggregateTevent<TTevent>(tevent), IInvoiceTevent<TTevent> where TTevent : IInvoiceTevent;
