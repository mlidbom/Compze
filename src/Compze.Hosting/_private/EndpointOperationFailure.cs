using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;

namespace Compze.Hosting._private;

///<summary>One endpoint's failure during an <see cref="EndpointOperationBatch"/>.</summary>
sealed class EndpointOperationFailure
{
   readonly Endpoint _endpoint;
   readonly string _operationName;

   ///<summary>Associates <paramref name="failure"/> with the endpoint and operation that failed.</summary>
   internal EndpointOperationFailure(Endpoint endpoint, string operationName, Exception failure)
   {
      _endpoint = endpoint;
      _operationName = operationName;
      Failure = failure;
   }

   ///<summary>The exception thrown by the operation.</summary>
   internal Exception Failure { get; }

   ///<summary>True for cancellation exceptions.</summary>
   internal bool WasCancelled => Failure is OperationCanceledException;

   ///<summary>Which endpoint failed to do what, and with which type of failure, such as "endpoint 'Hub' (…) failed to start with IOException".</summary>
   string Description => $"endpoint '{_endpoint.Name}' ({_endpoint.Id}) failed to {_operationName} with {Failure.GetType().Name}";

   ///<summary>One <see cref="AggregateException"/> of the failures of <paramref name="failures"/>, in their order, whose message says which endpoint<br/>
   /// failed to do what, and with which type of failure, after <paramref name="context"/> when it is given.</summary>
   ///<remarks>.NET appends each failure's own message to an <see cref="AggregateException"/>'s, in parentheses, in the order of its failures, so<br/>
   /// this message names no failure's message itself: "Endpoint 'Hub' (…) failed to start with IOException. (The file is in use.)"</remarks>
   internal static AggregateException CreateAggregateException(IReadOnlyList<EndpointOperationFailure> failures, string? context = null)
   {
      Argument.Assert(failures.Count > 0);
      var descriptions = string.Join("; ", failures.Select(it => it.Description));
      var message = context is null ? $"{char.ToUpperInvariant(descriptions[0])}{descriptions[1..]}." : $"{context}, and {descriptions}.";
      return new AggregateException(message, failures.Select(it => it.Failure));
   }
}
