- **`TeventStoreRegistrationBuilder.HandleTaggregate` takes a registration too,** for a taggregate class whose constructor takes
  services of the container: `HandleTaggregate<Invoice, IInvoiceTevent>(TrackedTransient.For<Invoice>().CreatedBy((TaggregateDependencies
  dependencies, TaxRates taxRates) => new Invoice(dependencies, taxRates)))`.
