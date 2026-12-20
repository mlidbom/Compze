using System.Globalization;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.HttpReads;

/// <summary>
/// One run of <c>InvokeHttpRead</c> in <c>HttpReads.ps1</c> against a <see cref="LateAnsweringServer"/>.<br/>
/// Records the warnings, the result or error, and how many reads reached the server.<br/>
/// <c>Invoke-HttpReadWithoutPausing.ps1</c> skips the delays between attempts. Only reads with delayed responses<br/>
/// have a timeout of <see cref="TimeoutOfALateRead"/>.
/// </summary>
public sealed class HttpReadRun
{
   /// <summary>Only a read meant to time out gets this short deadline. The whole scenario has a minute.</summary>
   internal static readonly TimeSpan TimeoutOfALateRead = TimeSpan.FromSeconds(1);

   static readonly string FolderOfTheseSpecifications = Path.Combine(AppContext.BaseDirectory, "HttpReads");
   static readonly string HttpReadsScript = Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles", ".github", "scripts", "lib", "HttpReads.ps1");

   const string WarningPrefix = "warning: ";
   const string ReturnedPrefix = "returned: ";
   const string FailedPrefix = "failed: ";

   HttpReadRun(Uri url, ProgramRun run, int readsTheServerGot)
   {
      Url = url;
      ReadsTheServerGot = readsTheServerGot;
      IReadOnlyList<string> printedLines = [..run.Output, ..run.Errors];
      Warnings = [..printedLines.Where(it => it.StartsWith(WarningPrefix, StringComparison.Ordinal)).Select(it => it[WarningPrefix.Length..])];
      Returned = printedLines.SingleOrDefault(it => it.StartsWith(ReturnedPrefix, StringComparison.Ordinal))?[ReturnedPrefix.Length..];
      Failure = printedLines.SingleOrDefault(it => it.StartsWith(FailedPrefix, StringComparison.Ordinal))?[FailedPrefix.Length..];
   }

   /// <summary>The URL the run read.</summary>
   public Uri Url { get; }

   /// <summary>The warnings the read wrote, in the order it wrote them.</summary>
   public IReadOnlyList<string> Warnings { get; }

   /// <summary>The response body, <see langword="null"/> when it failed.</summary>
   public string? Returned { get; }

   /// <summary>The error that caused the read to fail, <see langword="null"/> when it returned a response.</summary>
   public string? Failure { get; }

   /// <summary>The number of requests the server received, one per attempt.</summary>
   public int ReadsTheServerGot { get; }

   /// <summary>Reads a <see cref="LateAnsweringServer"/> that delays its first <paramref name="readsAnsweredLate"/> responses.</summary>
   internal static HttpReadRun OfAServerThatAnswersLate(int readsAnsweredLate)
   {
      using var server = LateAnsweringServer.ThatAnswersLate(readsAnsweredLate);
      var run = ProgramRun.Run("pwsh",
                              ["-NoProfile", "-NonInteractive", "-File", Path.Combine(FolderOfTheseSpecifications, "Invoke-HttpReadWithoutPausing.ps1"),
                               "-HttpReads", HttpReadsScript,
                               "-Uri", server.Address.ToString(),
                               "-ReadsAnsweredLate", readsAnsweredLate.ToString(CultureInfo.InvariantCulture),
                               "-TimeoutSec", ((int)TimeoutOfALateRead.TotalSeconds).ToString(CultureInfo.InvariantCulture)],
                              FolderOfTheseSpecifications,
                              TimeSpan.FromMinutes(1));
      return new HttpReadRun(server.Address, run, server.ReadsGot);
   }
}
