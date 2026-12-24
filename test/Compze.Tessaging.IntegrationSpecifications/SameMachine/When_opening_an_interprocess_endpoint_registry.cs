using Compze.Hosting.SameMachine;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

///<summary>Rejects invalid registry file names. Substituting characters could map two distinct registries to one file.</summary>
public class When_opening_an_interprocess_endpoint_registry : UniversalTestBase
{
   readonly TemporaryDirectory _directory = new();

   protected override void DisposeInternal() => _directory.Dispose();

   [XF] public void named_with_a_forward_slash_it_throws_an_ArgumentException() =>
      Invoking(() => InterprocessEndpointRegistry.OpenOrCreate("a/b", _directory.Directory).Dispose()).Must().Throw<ArgumentException>();

   [XF] public void named_with_a_backslash_it_throws_an_ArgumentException() =>
      Invoking(() => InterprocessEndpointRegistry.OpenOrCreate(@"a\b", _directory.Directory).Dispose()).Must().Throw<ArgumentException>();
}
