using Compze.Abstractions;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.CQRS.TeventStore.Invoices;

interface IInvoiceTevent : ITaggregateTeventWithIdentity
{
   interface IIssued : IInvoiceTevent, ITaggregateCreatedTevent
   {
      EntityId CustomerId { get; }
      decimal Amount { get; }
   }

   interface IAmountCorrected : IInvoiceTevent
   {
      decimal Amount { get; }
   }
}

interface IInvoiceTevent<out TTevent> : ITaggregateTevent<TTevent> where TTevent : IInvoiceTevent;
