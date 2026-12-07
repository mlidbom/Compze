namespace Compze.Internals.SystemCE._private;

///<summary>The physical processor cores the process can run on, as the operating system tells them: what<br/>
/// <see cref="EnvironmentCE.extension(Environment).PhysicalCoreCount"/> gives.</summary>
static partial class PhysicalProcessorCores
{
   ///<summary>How many there are, at least one and at most <see cref="Environment.ProcessorCount"/>: read once, at the first use.</summary>
   internal static int Count { get; } = Math.Clamp(CountTheOperatingSystemTells() ?? Environment.ProcessorCount, 1, Environment.ProcessorCount);

   ///<summary>How many cores the operating system tells the process may run on, or null where it doesn't tell.</summary>
   static int? CountTheOperatingSystemTells() =>
      OperatingSystem.IsWindows() ? OnWindows.CoresTheProcessMayRunOn()
    : OperatingSystem.IsLinux() ? OnLinux.CoresTheProcessMayRunOn()
    : OperatingSystem.IsMacOS() ? OnMacOS.PhysicalCores()
    : null;
}
