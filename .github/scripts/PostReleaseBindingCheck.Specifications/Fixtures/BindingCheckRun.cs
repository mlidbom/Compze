using System.Diagnostics;
using PostReleaseBindingCheck.Packages;

namespace PostReleaseBindingCheck.Specifications.Fixtures;

/// <summary>
/// One run of the post-release binding check's program on the nupkgs of <see cref="FixturePackage"/>s, from its command line,<br/>
/// as <c>Invoke-PostReleaseBindingCheck.ps1</c> and Compze.Utilities' publish workflow run it: its exit code, and the lines it printed.
/// </summary>
public sealed class BindingCheckRun
{
   static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

   BindingCheckRun(int exitCode, IReadOnlyList<string> printedLines)
   {
      ExitCode = exitCode;
      PrintedLines = printedLines;
   }

   public int ExitCode { get; }

   /// <summary>What the program wrote to its standard output, line by line.</summary>
   public IReadOnlyList<string> PrintedLines { get; }

   /// <summary>Runs the program with <paramref name="thisRelease"/> as <c>--this-release</c> and <paramref name="published"/> as <c>--published</c>.</summary>
   public static BindingCheckRun Of(IEnumerable<FixturePackage> thisRelease, IEnumerable<FixturePackage> published)
   {
      var startInfo = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
      startInfo.ArgumentList.Add(TheProgramsAssembly);
      startInfo.ArgumentList.Add("--this-release");
      foreach(var package in thisRelease) startInfo.ArgumentList.Add(package.NupkgPath);
      startInfo.ArgumentList.Add("--published");
      foreach(var package in published) startInfo.ArgumentList.Add(package.NupkgPath);

      var printedLines = new List<string>();
      var errorLines = new List<string>();
      using var process = new Process();
      process.StartInfo = startInfo;
      process.OutputDataReceived += (_, line) => { if(line.Data != null) printedLines.Add(line.Data); };
      process.ErrorDataReceived += (_, line) => { if(line.Data != null) errorLines.Add(line.Data); };
      process.Start();
      process.BeginOutputReadLine();
      process.BeginErrorReadLine();
      if(!process.WaitForExit(Timeout))
      {
         process.Kill(entireProcessTree: true);
         throw new TimeoutException($"The binding check did not exit within {Timeout}.");
      }

      process.WaitForExit(); // Waits for the last lines of output, which the timed wait does not.
      return errorLines.Count == 0
                ? new BindingCheckRun(process.ExitCode, printedLines)
                : throw new InvalidOperationException($"The binding check exited with {process.ExitCode}, writing errors:{Environment.NewLine}{string.Join(Environment.NewLine, errorLines)}");
   }

   /// <summary>The program's assembly, which the reference to its project copies beside the specifications', with its runtime configuration.</summary>
   static string TheProgramsAssembly => typeof(PostReleasePackageSet).Assembly.Location;
}
