using System.Diagnostics;
using System.Text;

namespace ScriptScenarios;

/// <summary>
/// One run of a program, such as git or pwsh, to its end: its exit code, and the lines it wrote to its standard output and its<br/>
/// standard error.
/// </summary>
public sealed class ProgramRun
{
   /// <summary>
   /// What the scenarios' programs inherit of the environment, changed: MSBuild leaves no node and no compiler server running<br/>
   /// after a build in a scenario's repository, which would hold the repository's folder open after the scenario; gh starts no<br/>
   /// process to send its telemetry, which outlives gh in the temporary folder and would hold that open; nothing asks for input<br/>
   /// or prints in colour.
   /// </summary>
   /// <remarks>
   /// gh 2.106 starts <c>gh send-telemetry</c> as it ends, detached, in the temporary folder, so as not to hold the folder it ran in.<br/>
   /// A scenario's temporary folder is its own, deleted as soon as the scenario has run: on CI's Windows runners, in 5 of 218 runs of<br/>
   /// ReleaseScripts.Specifications, that child still held it, "being used by another process" (flake hunts 48811922342 and<br/>
   /// 48822355254, 2026-12-11). And a scenario reaches GitHub through its stand-in alone, where telemetry would go to GitHub itself.
   /// </remarks>
   static readonly IReadOnlyDictionary<string, string> EnvironmentOfEveryRun = new Dictionary<string, string>
   {
      ["MSBUILDDISABLENODEREUSE"] = "1",
      ["UseSharedCompilation"] = "false",
      ["GH_TELEMETRY"] = "false",
      ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
      ["DOTNET_NOLOGO"] = "1",
      ["GIT_TERMINAL_PROMPT"] = "0",
      ["NO_COLOR"] = "1"
   };

   /// <summary>
   /// The variables that name the files through which GitHub Actions has a step's programs write to the job: its summary, the step's<br/>
   /// outputs, and the environment, path and state of its later steps. No scenario's program inherits them. In a CI job each would<br/>
   /// write to the job's own files, from every scenario running at once, which collide on them: "The process cannot access the file<br/>
   /// … step_summary_… because it is being used by another process". A scenario that reads what a script writes to one gives it a file<br/>
   /// of its own.
   /// </summary>
   static readonly IReadOnlyList<string> FilesOfTheGitHubActionsJob = ["GITHUB_STEP_SUMMARY", "GITHUB_OUTPUT", "GITHUB_ENV", "GITHUB_PATH", "GITHUB_STATE"];

   ProgramRun(int exitCode, IReadOnlyList<string> output, IReadOnlyList<string> errors)
   {
      ExitCode = exitCode;
      Output = output;
      Errors = errors;
   }

   public int ExitCode { get; }

   /// <summary>What the program wrote to its standard output, line by line.</summary>
   public IReadOnlyList<string> Output { get; }

   /// <summary>What the program wrote to its standard error, line by line.</summary>
   public IReadOnlyList<string> Errors { get; }

   /// <summary>Runs <paramref name="program"/> with <paramref name="arguments"/> in <paramref name="workingDirectory"/>, and waits for its end.</summary>
   public static ProgramRun Of(string program, IEnumerable<string> arguments, string workingDirectory, TimeSpan timeout, IReadOnlyDictionary<string, string>? environment = null)
   {
      var startInfo = new ProcessStartInfo(program)
                      {
                         WorkingDirectory = workingDirectory,
                         UseShellExecute = false,
                         CreateNoWindow = true,
                         RedirectStandardOutput = true,
                         RedirectStandardError = true,
                         StandardOutputEncoding = Encoding.UTF8,
                         StandardErrorEncoding = Encoding.UTF8
                      };
      foreach(var argument in arguments) startInfo.ArgumentList.Add(argument);
      foreach(var name in FilesOfTheGitHubActionsJob) startInfo.Environment.Remove(name);
      foreach(var (name, value) in EnvironmentOfEveryRun.Concat(environment ?? new Dictionary<string, string>())) startInfo.Environment[name] = value;
      startInfo.Environment["SCRIPT_SCENARIOS_PROBE_FOLDER"] = Probe.Folder;
      var startedAt = DateTime.Now;
      var took = Stopwatch.StartNew();

      var output = new List<string>();
      var errors = new List<string>();
      using var process = new Process();
      process.StartInfo = startInfo;
      process.OutputDataReceived += (_, line) => { if(line.Data != null) lock(output) output.Add(line.Data); };
      process.ErrorDataReceived += (_, line) => { if(line.Data != null) lock(errors) errors.Add(line.Data); };
      process.Start();
      process.BeginOutputReadLine();
      process.BeginErrorReadLine();
      if(!process.WaitForExit(timeout))
      {
         process.Kill(entireProcessTree: true);
         throw new TimeoutException($"{program} {string.Join(' ', startInfo.ArgumentList)} did not exit within {timeout}. It wrote:{Environment.NewLine}{string.Join(Environment.NewLine, output.Concat(errors))}");
      }

      process.WaitForExit(); // Waits for the last lines of output, which the timed wait does not.
      if(took.ElapsedMilliseconds >= 1000) Probe.Write($"program run took {took.ElapsedMilliseconds} ms, from {startedAt:HH:mm:ss.fff}: {program} {string.Join(' ', startInfo.ArgumentList.Take(4))}");
      return new ProgramRun(process.ExitCode, output, errors);
   }

   /// <summary>This run, when it exited with 0; throws, saying what the program wrote, when it didn't.</summary>
   public ProgramRun Succeeded(string whatItDid) =>
      ExitCode == 0
         ? this
         : throw new InvalidOperationException($"{whatItDid} failed with exit code {ExitCode}:{Environment.NewLine}{string.Join(Environment.NewLine, Output.Concat(Errors))}");
}
