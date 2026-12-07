using System.Diagnostics;
using System.Globalization;

namespace Compze.Internals.SystemCE.Tests;

///<summary><see cref="EnvironmentCE.extension(Environment).PhysicalCoreCount"/> counts each physical core once, however many hardware threads it<br/>
/// runs: checked against what the operating system reports by another way than the one it reads, for a test process that may run on every<br/>
/// processor, as test runs do.</summary>
public class When_counting_the_physical_cores_the_process_can_run_on
{
   [XF] public void there_is_at_least_one() => Environment.PhysicalCoreCount.Must().BeGreaterThanOrEqualTo(1);

   [XF] public void there_are_no_more_than_the_processor_count() => Environment.PhysicalCoreCount.Must().BeLessThanOrEqualTo(Environment.ProcessorCount);

   [XF] public void the_count_is_the_cores_the_operating_system_reports_up_to_the_processor_count()
   {
      Assert.SkipUnless(OperatingSystem.IsWindows() || OperatingSystem.IsLinux(), "Checked against another way to count the cores on Windows and Linux only.");
      var reported = OperatingSystem.IsWindows() ? CoresWindowsManagementInstrumentationReports() : CoresProcCpuinfoReports();
      Environment.PhysicalCoreCount.Must().Be(Math.Min(reported, Environment.ProcessorCount));
   }

   ///<summary>The cores of every processor, as WMI's Win32_Processor reports them, through PowerShell.</summary>
   static int CoresWindowsManagementInstrumentationReports()
   {
      using var powerShell = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", "(Get-CimInstance Win32_Processor | Measure-Object -Property NumberOfCores -Sum).Sum"])
                                           {
                                              RedirectStandardOutput = true,
                                              UseShellExecute = false,
                                              CreateNoWindow = true
                                           })!;
      var output = powerShell.StandardOutput.ReadToEnd();
      powerShell.WaitForExit();
      return int.Parse(output.Trim(), CultureInfo.InvariantCulture);
   }

   ///<summary>The cores in /proc/cpuinfo: each distinct pair of a processor's <c>physical id</c> and <c>core id</c>.</summary>
   static int CoresProcCpuinfoReports() =>
      File.ReadAllText("/proc/cpuinfo")
          .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
          .Select(processor => (Package: ValueIn(processor, "physical id"), Core: ValueIn(processor, "core id")))
          .Distinct()
          .Count();

   static string ValueIn(string processor, string field) =>
      processor.Split('\n')
               .Select(line => line.Split(':', 2))
               .Single(it => it[0].Trim() == field)[1]
               .Trim();
}
