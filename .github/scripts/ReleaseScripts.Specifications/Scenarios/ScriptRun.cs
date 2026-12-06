namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>A run of a release script in a scenario's repository: its exit code, and what it printed.</summary>
public sealed class ScriptRun
{
   internal ScriptRun(ProgramRun run)
   {
      ExitCode = run.ExitCode;
      PrintedLines = [..run.Output, ..run.Errors];
   }

   /// <summary>0 when the script passed, or succeeded; 1 when it refused, or failed.</summary>
   public int ExitCode { get; }

   /// <summary>What the script printed, as plain text, line by line: what it wrote to each of PowerShell's streams, the errors last.</summary>
   public IReadOnlyList<string> PrintedLines { get; }

   /// <summary>The <see cref="PrintedLines"/>, each ending in <c>\n</c> but the last: for asserting that it printed some lines in a row, as <see cref="Lines"/> joins them.</summary>
   public string PrintedText => Lines([..PrintedLines]);

   /// <summary>The lines joined as <see cref="PrintedText"/> joins them.</summary>
   public static string Lines(params string[] lines) => string.Join('\n', lines);
}
