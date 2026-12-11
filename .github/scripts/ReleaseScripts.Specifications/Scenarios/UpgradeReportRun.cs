using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>A run of <c>C-Get-CompzeUpgradeReport</c> on a scenario's <see cref="ConsumerRepository"/>: what it printed, as a whole and by section.</summary>
public sealed class UpgradeReportRun
{
   internal UpgradeReportRun(ScriptRun run) => Run = run;

   public ScriptRun Run { get; }

   /// <summary>
   /// The section under <c>== <paramref name="heading"/> ==</c>: its lines up to the next section's heading, the heading included,<br/>
   /// joined as <see cref="ScriptRun.PrintedText"/> joins them.
   /// </summary>
   public string Section(string heading)
   {
      var lines = Run.PrintedLines;
      var start = lines.ToList().IndexOf($"== {heading} ==");
      if(start < 0) throw new InvalidOperationException($"The report has no section '{heading}'. It printed:{Environment.NewLine}{Run.PrintedText}");
      var end = start + 1;
      while(end < lines.Count && !IsAHeading(lines[end])) end++;
      return ScriptRun.Lines([..lines.Skip(start).Take(end - start)]);
   }

   static bool IsAHeading(string line) => line.StartsWith("== ", StringComparison.Ordinal) && line.EndsWith(" ==", StringComparison.Ordinal);
}
