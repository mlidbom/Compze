using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>A valid best-effort tevent whose setter fails when the subscriber's serializer constructs its copy.</summary>
public class TeventWithFailingSetter : IRemotableTevent
{
   internal const string Failure = "The subscriber could not restore the tevent property.";
   public int Number
   {
      get => 1;
      set => throw new InvalidOperationException(Failure);
   }
}
