using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.AtLeastOnce;

public sealed class SynchronousOutsideStep : IAtLeastOnceTommand
{
   public TessageId Id { get; } = TessageId.New();
}
