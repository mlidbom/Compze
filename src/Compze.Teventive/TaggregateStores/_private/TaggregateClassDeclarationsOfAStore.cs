using Compze.Teventive.TaggregateStores._internal;

namespace Compze.Teventive.TaggregateStores._private;

///<summary>The declarations of the taggregate classes one store keeps, each store's member of the container's component set of them,<br/>
/// from which <see cref="TaggregateInstantiator"/> builds every class of every store.</summary>
sealed class TaggregateClassDeclarationsOfAStore
{
   internal TaggregateClassDeclarationsOfAStore(IEnumerable<TaggregateClassDeclaration> declarations) => Declarations = [..declarations];

   internal IReadOnlyList<TaggregateClassDeclaration> Declarations { get; }
}
