using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.EndpointCatalog;

///<summary>Another process requested handover during startup after this process claimed the endpoint.<br/>
/// <see cref="IEndpoint.Stopped"/> completes after handover. The interruption is distinct from caller cancellation.</summary>
class EndpointHandoverDuringStartupException : Exception
{
   internal EndpointHandoverDuringStartupException(EndpointConfiguration endpoint, OperationCanceledException interruption)
      : base($"The start of endpoint '{endpoint.Name}' ({endpoint.Id}) was interrupted: another process requested the endpoint during the start, so the endpoint hands itself over to that process instead of starting. Its {nameof(IEndpoint.Stopped)} task completes once it has handed itself over.",
             interruption) {}
}
