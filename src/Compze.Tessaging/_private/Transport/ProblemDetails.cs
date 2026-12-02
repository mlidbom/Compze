using JetBrains.Annotations;

namespace Compze.Tessaging._private.Transport;

#pragma warning disable CA1812 // Instantiated via JSON deserialization
[UsedImplicitly] class ProblemDetails
{
   public string Type { get; init; } = "";
   public string Title { get; init; } = "";
   public int Status { get; init; }
   public string Detail { get; init; } = "";
   public string Instance { get; init; } = "";
}
