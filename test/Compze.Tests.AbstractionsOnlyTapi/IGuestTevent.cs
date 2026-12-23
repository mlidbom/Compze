using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.AbstractionsOnlyTapi;

///<summary>What the greeter's guests did: tevents that each subscribing endpoint handles exactly once.</summary>
public interface IGuestTevent : IExactlyOnceTevent
{
   ///<summary>The guest <see cref="Name"/> names arrived.</summary>
   interface Arrived : IGuestTevent
   {
      string Name { get; }
   }
}
