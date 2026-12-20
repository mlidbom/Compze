using Compze.Tessaging.Endpoints;
using Compze.Threading.Tasks;

namespace Compze.Hosting._private;

///<summary>Runs a lifecycle operation concurrently on the endpoints of an <see cref="EndpointHost"/><br/>
/// and collects their individual outcomes.</summary>
sealed class EndpointOperationBatch
{
   readonly string _operationName;
   readonly IReadOnlyList<(Endpoint Endpoint, Task Operation)> _operations;

   EndpointOperationBatch(string operationName, IReadOnlyList<(Endpoint Endpoint, Task Operation)> operations)
   {
      _operationName = operationName;
      _operations = operations;
   }

   ///<summary>Runs <paramref name="operation"/>, which <paramref name="operationName"/> names, such as "start", on each of <paramref name="endpoints"/>, all at once.</summary>
   internal static EndpointOperationBatch Run(string operationName, IEnumerable<Endpoint> endpoints, Func<Endpoint, Task> operation) =>
      new(operationName, [..endpoints.Select(endpoint => (endpoint, operation(endpoint)))]);

   ///<summary>Waits for all operations to finish without rethrowing their failures.</summary>
   internal async Task AwaitCompletionAsync() => await Task.WhenAll(_operations.Select(it => it.Operation)).caf(ConfigureAwaitOptions.SuppressThrowing);

   ///<summary>True if every operation succeeded.</summary>
   internal bool Succeeded => _operations.All(it => it.Operation.IsCompletedSuccessfully);

   ///<summary>Endpoints whose operation succeeded, in registration order.</summary>
   internal IReadOnlyList<Endpoint> SuccessfulEndpoints => [.._operations.Where(it => it.Operation.IsCompletedSuccessfully).Select(it => it.Endpoint)];

   ///<summary>Failures in endpoint order, including a <see cref="TaskCanceledException"/> for each canceled operation.</summary>
   internal IReadOnlyList<EndpointOperationFailure> Failures =>
   [
      .._operations.SelectMany(it => GetFailures(it.Operation).Select(failure => new EndpointOperationFailure(it.Endpoint, _operationName, failure)))
   ];

   static IEnumerable<Exception> GetFailures(Task operation) => operation.IsCanceled ? [new TaskCanceledException(operation)] : operation.Exception?.InnerExceptions ?? [];
}
