using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.CompzePackagesUpgrade;

/// <summary>
/// The base of the specifications of <c>C-Upgrade-CompzePackages</c>: scenarios on which it runs in a repository that uses Compze's<br/>
/// packages, the scenario's <see cref="Consumer"/>, as a person runs it there to upgrade them.
/// </summary>
public abstract class CompzePackagesUpgradeSpecification : ScenarioSpecification<ScenarioRepository, UpgradeOfCompzePackagesRun>
{
   protected CompzePackagesUpgradeSpecification() => Given(repository => Consumer = repository.AddConsumerRepository());

   /// <summary>The repository that uses Compze's packages, where the command runs.</summary>
   protected ConsumerRepository Consumer { get; private set; } = null!;

   protected override UpgradeOfCompzePackagesRun Run(ScenarioRepository repository) => repository.RunUpgradeOfCompzePackages(Consumer);

   /// <summary>What the command printed, as <see cref="ScriptRun.PrintedText"/>.</summary>
   protected string Printed => Outcome.Run.PrintedText;

   /// <summary>The text of the consumer's file at <paramref name="path"/> after the command, with its lines ending in <c>\n</c>.</summary>
   protected string TextOf(string path) => Outcome.TextOf(path);

   protected static string Lines(params string[] lines) => ScriptRun.Lines(lines);

   /// <summary>A <c>PackageVersion</c> line as <see cref="ConsumerRepository.WritePackagesProps"/> writes it.</summary>
   protected static string PackageVersionLine(string packageId, string version) => $"""<PackageVersion Include="{packageId}" Version="{version}" />""";
}
