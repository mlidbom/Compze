using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A run of <c>C-Upgrade-CompzePackages</c> on a scenario's <see cref="ConsumerRepository"/>: what it printed, and the repository's files<br/>
/// as the run left them, which outlive the scenario's folder.
/// </summary>
public sealed class UpgradeOfCompzePackagesRun
{
   /// <summary>The text of each file of the repository but git's own, by its path from the repository's root, with forward slashes.</summary>
   readonly IReadOnlyDictionary<string, string> _files;

   internal UpgradeOfCompzePackagesRun(ScriptRun run, ConsumerRepository consumer)
   {
      Run = run;
      _files = Directory.EnumerateFiles(consumer.Root, "*", SearchOption.AllDirectories)
                        .Select(file => Path.GetRelativePath(consumer.Root, file).Replace('\\', '/'))
                        .Where(path => !path.StartsWith(".git/", StringComparison.Ordinal))
                        .ToDictionary(path => path, consumer.ReadFile, StringComparer.Ordinal);
   }

   public ScriptRun Run { get; }

   /// <summary>The text of the file at <paramref name="path"/>, from the repository's root, after the run, with its lines ending in <c>\n</c>.</summary>
   public string TextOf(string path) =>
      _files.TryGetValue(path, out var text) ? text : throw new InvalidOperationException($"The consumer's repository has no file {path} after the run. It has: {string.Join(", ", _files.Keys)}");
}
