using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ComparingPublicApi;

/// <summary>
/// <c>C-Compare-PublicApi -SinceRelease</c> runs on the commit of a release of Compze.Library at Compze's one version 1.1.0, last<br/>
/// released as 1.0.0. Its class Registry implements the public IRegistryAndAnnouncer, which derives from the public IRegistry and<br/>
/// IAnnouncer, and the internal ICancellableRegistry. The release adds the internal ITellingAnnouncer to what it implements, which<br/>
/// changes the order DocFX lists the public interfaces it implements in, as Compze.Hosting's InterprocessEndpointRegistry's did: the<br/>
/// same interfaces, in another order.
/// </summary>
public class When_a_release_adds_an_internal_interface_that_reorders_the_public_interfaces_a_type_lists : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   public When_a_release_adds_an_internal_interface_that_reorders_the_public_interfaces_a_type_lists() => Given(repository =>
   {
      var library = repository.AddPackage("Compze.Library");
      library.WriteSourceFile("Interfaces.cs",
                              "namespace Compze.Library;",
                              "public interface IRegistry;",
                              "public interface IAnnouncer;",
                              "public interface IRegistryAndAnnouncer : IRegistry, IAnnouncer;",
                              "internal interface ICancellableRegistry : IRegistry;",
                              "internal interface ITellingAnnouncer : IAnnouncer;");
      library.WriteSourceFile("Registry.cs", "namespace Compze.Library;", "public class Registry : IRegistryAndAnnouncer, ICancellableRegistry;");
      repository.Commit("Add the library");
      repository.ReleaseCurrentVersion();

      library.WriteSourceFile("Registry.cs", "namespace Compze.Library;", "public class Registry : IRegistryAndAnnouncer, ICancellableRegistry, ITellingAnnouncer;");
      repository.SetVersion("1.1.0");
      repository.Commit("Prepare the release");
   });

   protected override ScriptRun Run(ScenarioRepository repository) =>
      repository.RunDevScriptsCommand("C-Compare-PublicApi -SinceRelease -Head HEAD");

   [XF] public void it_succeeds() => Outcome.ExitCode.Must().Be(0);

   [XF] public void it_reports_no_change_to_the_librarys_public_API() =>
      Outcome.PrintedText.Must().Contain("Changed files, but not their public API: Compze.Library.");
}
