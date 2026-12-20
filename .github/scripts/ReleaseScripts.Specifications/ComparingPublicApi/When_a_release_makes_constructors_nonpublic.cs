using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ComparingPublicApi;

/// <summary>
/// A library replaces implicit constructors and a declared parameterless constructor with ones only the library can call.
/// </summary>
public class When_a_release_makes_constructors_nonpublic : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   public When_a_release_makes_constructors_nonpublic() => Given(repository =>
   {
      var library = repository.AddPackage("Compze.Library");
      library.WriteSourceFile("Construction.cs",
                              "namespace Compze.Library;",
                              "public class Catalogue { static Catalogue() {} }",
                              "public class Outer<T> { public abstract class Entry<TValue>; }",
                              "public class Declared { public Declared() {} }");
      repository.Commit("Add the library");
      repository.ReleaseCurrentVersion();

      library.WriteSourceFile("Construction.cs",
                              "namespace Compze.Library;",
                              "public class Catalogue { static Catalogue() {} private Catalogue() {} }",
                              "public class Outer<T> { public abstract class Entry<TValue> { internal Entry(int key) {} } }",
                              "public class Declared { internal Declared() {} }");
      repository.SetVersion("1.1.0");
      repository.Commit("Restrict construction to the library");
   });

   protected override ScriptRun Run(ScenarioRepository repository) =>
      repository.RunDevScriptsCommand("C-Compare-PublicApi -SinceRelease -Head HEAD");

   [XF] public void it_succeeds() => Outcome.ExitCode.Must().Be(0);

   [XF] public void it_reports_the_loss_of_the_implicit_public_constructor_despite_the_static_constructor() =>
      Outcome.PrintedText.Must().Contain("- removed: `public Catalogue() (implicit)`");

   [XF] public void it_reports_the_loss_of_the_implicit_protected_constructor_of_the_nested_generic_class() =>
      Outcome.PrintedText.Must().Contain("- removed: `protected Entry() (implicit)`");

   [XF] public void it_distinguishes_the_declared_constructor_from_an_implicit_one() =>
      Outcome.PrintedText.Must().Contain("- removed: `public Declared()`");
}
