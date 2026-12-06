using PostReleaseBindingCheck.Failures;
using PostReleaseBindingCheck.Packages;

namespace PostReleaseBindingCheck;

/// <summary>
/// The command-line entry point of the post-release binding check (see README.md): loads the<br/>
/// <see cref="PostReleasePackageSet"/> from the nupkg files named by the <see cref="CommandLineArguments"/>,<br/>
/// and prints the <see cref="BindingFailureReport"/> when it finds any <see cref="BindingFailure"/>.<br/>
/// Exits with 1 when the report <see cref="BindingFailureReport.FailsTheRelease"/>, and with 0 otherwise. Silent when the set binds.
/// </summary>
static class Program
{
   static int Main(string[] arguments)
   {
      var commandLine = CommandLineArguments.Parse(arguments);
      using var packageSet = PostReleasePackageSet.Load(commandLine.ThisReleaseNupkgs, commandLine.PublishedNupkgs);
      var failures = packageSet.FindBindingFailures();
      if(failures.Count == 0) return 0;

      var report = new BindingFailureReport(failures);
      Console.Write(report);
      return report.FailsTheRelease ? 1 : 0;
   }
}
