using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ConsumersTheReleaseMayBreak;

/// <summary>
/// <c>C-Find-ConsumersTheReleaseMayBreak</c> runs on the commit of a release of Compze.Library 1.1.0, last released as 1.0.0, with a<br/>
/// consumer repository that names its class Registry. Registry implements the public IRegistryAndAnnouncer, which derives from the<br/>
/// public IRegistry and IAnnouncer, and the internal ICancellableRegistry. The release adds the internal ITellingAnnouncer to what it<br/>
/// implements, which changes the order DocFX lists the public interfaces it implements in, as Compze.Hosting's<br/>
/// InterprocessEndpointRegistry's did: the same interfaces, in another order.
/// </summary>
public class When_a_release_adds_an_internal_interface_that_reorders_the_public_interfaces_a_type_lists : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   ConsumerRepository _consumer = null!;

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
      repository.Release(library);

      _consumer = repository.AddConsumerRepository();
      var app = _consumer.AddProject("App/App.csproj");
      app.ReferencePackage(library.Id, library.Version);
      _consumer.WriteFile("App/Registries.cs", "using Compze.Library;", "static class Registries", "{", "   public static Registry? Current { get; set; }", "}");
      _consumer.Commit("Use the library");

      library.WriteSourceFile("Registry.cs", "namespace Compze.Library;", "public class Registry : IRegistryAndAnnouncer, ICancellableRegistry, ITellingAnnouncer;");
      library.SetVersion("1.1.0");
      repository.Commit("Prepare the release");
   });

   protected override ScriptRun Run(ScenarioRepository repository) =>
      repository.RunDevScriptsCommand($"C-Find-ConsumersTheReleaseMayBreak -Repositories '{_consumer.Root}'");

   [XF] public void it_succeeds() => Outcome.ExitCode.Must().Be(0);

   [XF] public void it_finds_nothing_in_the_library_that_can_break_a_consumers_build() =>
      Outcome.PrintedText.Must().Contain("Nothing that can break a consumer's build, since `Compze.Library/v1.0.0`.");
}
