using Compze.Internals.Contracts;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>The tevents to publish and tommands to send in the transaction that completes a tommand.
/// Their order is the order in which the completion issues them.</summary>
public sealed class TommandHandlerResult
{
   internal IReadOnlyList<IAtLeastOnceTessage> Tessages { get; }

   public TommandHandlerResult(params IAtLeastOnceTessage[] tessages)
   {
      Argument.NotNull(tessages);
      Tessages = [..tessages];
      foreach(var tessage in Tessages)
      {
         Argument.Assert(tessage is IExactlyOnceTevent ^ tessage is IAtLeastOnceTommand,
                         () => "Each result item must be either an exactly-once tevent or an at-least-once tommand.");
         Argument.NotNull(tessage.Id);
      }
   }
}
