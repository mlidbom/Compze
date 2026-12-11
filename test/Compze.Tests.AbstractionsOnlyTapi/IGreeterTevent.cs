using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.AbstractionsOnlyTapi;

///<summary>What the greeter did: the tevents the greeter's subscribers subscribe to.</summary>
public interface IGreeterTevent : IRemotableTevent
{
   ///<summary>The greeter greeted the person <see cref="Name"/> names.</summary>
   interface Greeted : IGreeterTevent
   {
      string Name { get; }
   }
}
