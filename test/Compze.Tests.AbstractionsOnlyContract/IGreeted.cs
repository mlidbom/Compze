using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.AbstractionsOnlyContract;

///<summary>The greeter greeted the person <see cref="Name"/> names: the tevent the greeter's subscribers subscribe to.</summary>
public interface IGreeted : IRemotableTevent
{
   string Name { get; }
}
