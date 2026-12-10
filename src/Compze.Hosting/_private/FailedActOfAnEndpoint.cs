using Compze.Contracts;
using Compze.Tessaging.Endpoints;

namespace Compze.Hosting._private;

///<summary>What an endpoint's act, such as its start, failed with: see <see cref="ActOnEachEndpoint"/>.</summary>
sealed class FailedActOfAnEndpoint
{
   readonly Endpoint _endpoint;
   readonly string _act;

   ///<summary>The act of <paramref name="endpoint"/> that <paramref name="act"/> names, such as "start", which failed with <paramref name="failure"/>.</summary>
   internal FailedActOfAnEndpoint(Endpoint endpoint, string act, Exception failure)
   {
      _endpoint = endpoint;
      _act = act;
      Failure = failure;
   }

   ///<summary>What the act failed with.</summary>
   internal Exception Failure { get; }

   ///<summary>Whether the act was cancelled rather than failed.</summary>
   internal bool WasCancelled => Failure is OperationCanceledException;

   ///<summary>Which endpoint failed to do what, and with which type of failure, such as "endpoint 'Hub' (…) failed to start with IOException".</summary>
   string WhatFailed => $"endpoint '{_endpoint.Name}' ({_endpoint.Id}) failed to {_act} with {Failure.GetType().Name}";

   ///<summary>One <see cref="AggregateException"/> of the failures of <paramref name="failedActs"/>, in their order, whose message says which endpoint<br/>
   /// failed to do what, and with which type of failure, after <paramref name="whatHappenedFirst"/> when it is given.</summary>
   ///<remarks>.NET appends each failure's own message to an <see cref="AggregateException"/>'s, in parentheses, in the order of its failures, so<br/>
   /// this message names no failure's message itself: "Endpoint 'Hub' (…) failed to start with IOException. (The file is in use.)"</remarks>
   internal static AggregateException AsOne(IReadOnlyList<FailedActOfAnEndpoint> failedActs, string? whatHappenedFirst = null)
   {
      Argument.Assert(failedActs.Count > 0);
      var whatFailed = string.Join("; ", failedActs.Select(it => it.WhatFailed));
      var message = whatHappenedFirst is null ? $"{char.ToUpperInvariant(whatFailed[0])}{whatFailed[1..]}." : $"{whatHappenedFirst}, and {whatFailed}.";
      return new AggregateException(message, failedActs.Select(it => it.Failure));
   }
}
