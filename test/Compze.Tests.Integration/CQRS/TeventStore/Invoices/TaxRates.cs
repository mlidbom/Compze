namespace Compze.Tests.Integration.CQRS.TeventStore.Invoices;

///<summary>A singleton service of the container, which each <see cref="Invoice"/> takes in its constructor.</summary>
class TaxRates
{
   const decimal ValueAddedTax = 0.25m;

   internal decimal AddTax(decimal amount) => amount * (1 + ValueAddedTax);
}
