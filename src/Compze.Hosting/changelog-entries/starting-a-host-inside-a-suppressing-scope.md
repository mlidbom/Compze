- **Fixed: a host started inside a `TransactionScope` that suppresses the transaction could fail to stop its other endpoints when
  one of them stopped on a fatal failure,** once the scope had ended. `IEndpointHost.Stopped` then didn't complete until the
  application had stopped the others itself.
