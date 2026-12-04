using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.AtLeastOnce;

public sealed class OutsideStep(int number) : IAtLeastOnceTommand
{
   public int Number { get; } = number;
   public TessageId Id { get; } = TessageId.New();
}
