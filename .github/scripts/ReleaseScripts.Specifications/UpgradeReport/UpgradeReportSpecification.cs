using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.UpgradeReport;

/// <summary>
/// The base of the upgrade report's specifications: scenarios on which <c>C-Get-CompzeUpgradeReport</c> runs in a repository that uses<br/>
/// Compze's packages, the scenario's <see cref="Consumer"/>, as a person runs it there before upgrading them.
/// </summary>
public abstract class UpgradeReportSpecification : ScenarioSpecification<ScenarioRepository, UpgradeReportRun>
{
   protected UpgradeReportSpecification() => Given(repository => Consumer = repository.AddConsumerRepository());

   /// <summary>The repository that uses Compze's packages, where the report runs.</summary>
   protected ConsumerRepository Consumer { get; private set; } = null!;

   protected override UpgradeReportRun Run(ScenarioRepository repository) => repository.RunUpgradeReport(Consumer);

   /// <summary>What the report printed, as <see cref="ScriptRun.PrintedText"/>.</summary>
   protected string Printed => Outcome.Run.PrintedText;

   protected static string Lines(params string[] lines) => ScriptRun.Lines(lines);
}
