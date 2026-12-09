using System.Reflection;
using System.Runtime.Loader;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.TypeIdentifiers.Specifications;

/// <summary>
/// A stable spelling names its assembly, which a map loads in the current contextual reflection context, as a plugin's
/// context loads its own copy of an assembly. One map serves every container of equal declarations in the process,
/// whichever context it runs in, so what a spelling resolved to in one context is no answer in another: the map read the
/// spelling with no context set, then reads it again in a context that can't load the spelling's assembly.
/// </summary>
public class When_a_map_reads_a_stable_spelling_again_in_a_context_that_cannot_load_its_assembly
{
   readonly Exception? _thrownInThatContext;
   readonly Type _readAgainOutsideThatContext;

   public When_a_map_reads_a_stable_spelling_again_in_a_context_that_cannot_load_its_assembly()
   {
      var map = new TypeMapBuilder().UseStableNameStrategyForAssemblyContaining<RegistrationTestEntity>().Build();
      var spelling = map.GetId(typeof(RegistrationTestEntity)).CanonicalString;
      map.GetId(spelling);

      var context = new CannotLoadTheAssemblyOfRegistrationTestEntity();
      try
      {
         using(context.EnterContextualReflection())
            _thrownInThatContext = Record.Exception(() => map.GetId(spelling));
      }
      finally
      {
         context.Unload();
      }

      _readAgainOutsideThatContext = map.GetId(spelling).Type;
   }

   [XF] public void in_that_context_it_throws_the_contexts_load_failure()
      => _thrownInThatContext.Must().Satisfy(it => it is FileLoadException && it.GetBaseException().Message == CannotLoadTheAssemblyOfRegistrationTestEntity.Failure);

   [XF] public void outside_that_context_it_reads_the_type_again() => _readAgainOutsideThatContext.Must().Be(typeof(RegistrationTestEntity));

   sealed class CannotLoadTheAssemblyOfRegistrationTestEntity() : AssemblyLoadContext(isCollectible: true)
   {
      internal const string Failure = "The deployed assembly conflicts with the required version.";

      protected override Assembly? Load(AssemblyName assemblyName) =>
         assemblyName.Name == typeof(RegistrationTestEntity).Assembly.GetName().Name ? throw new FileLoadException(Failure) : null;
   }
}
