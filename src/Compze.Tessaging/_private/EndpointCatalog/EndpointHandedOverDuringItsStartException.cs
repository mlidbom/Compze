using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.EndpointCatalog;

///<summary>What the start of an endpoint that hands over between processes throws when another process asks for the endpoint during the<br/>
/// start, once it has claimed the endpoint, such as while it runs its work when claimed: the endpoint then hands itself over to that<br/>
/// process at once, instead of starting. Its <see cref="IEndpoint.Stopped"/> task completes once it has handed itself over. Not a<br/>
/// cancellation, which the start's caller would read as its own: nothing the caller did ended the start.</summary>
class EndpointHandedOverDuringItsStartException : Exception
{
   internal EndpointHandedOverDuringItsStartException(EndpointConfiguration endpoint, OperationCanceledException interruption)
      : base($"The start of endpoint '{endpoint.Name}' ({endpoint.Id}) was interrupted: another process asked for the endpoint during the start, so the endpoint hands itself over to that process instead of starting. Its {nameof(IEndpoint.Stopped)} task completes once it has handed itself over.",
             interruption) {}
}
