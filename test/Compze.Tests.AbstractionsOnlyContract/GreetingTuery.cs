using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.AbstractionsOnlyContract;

///<summary>Gets the <see cref="Greeting"/> of the person <see cref="Name"/> names.</summary>
public class GreetingTuery : Remotable.NonTransactional.Tueries.Tuery<Greeting>
{
   public string Name { get; set; } = "";
}
