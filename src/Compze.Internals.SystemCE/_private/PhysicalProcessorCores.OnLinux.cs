using System.Globalization;
using System.Runtime.Versioning;

namespace Compze.Internals.SystemCE._private;

static partial class PhysicalProcessorCores
{
   ///<summary>The physical cores as Linux tells them: the logical processors, its CPUs, the process may run on, in /proc/self/status, and<br/>
   /// for each CPU the CPUs of its core, in the processor topology under /sys, the same list for every CPU of one core.</summary>
   [SupportedOSPlatform("linux")]
   static class OnLinux
   {
      const string TheProcessesStatus = "/proc/self/status";
      const string CpusAllowedList = "Cpus_allowed_list:";

      ///<summary>The files under a CPU's topology folder that list the CPUs of its core, newest kernels' first: <c>core_cpus_list</c> since<br/>
      /// Linux 5.6, and <c>thread_siblings_list</c> before.</summary>
      static readonly string[] ListsOfTheCpusOfACore = ["core_cpus_list", "thread_siblings_list"];

      ///<summary>The cores with a CPU the process may run on: null if the kernel doesn't give the processor topology under /sys, as in<br/>
      /// some containers and sandboxes.</summary>
      internal static int? CoresTheProcessMayRunOn()
      {
         var cpusOfTheirCores = CpusTheProcessMayRunOn().Select(CpusOfTheCoreOf).ToList();
         return cpusOfTheirCores.Any(it => it == null) ? null : cpusOfTheirCores.Distinct(StringComparer.Ordinal).Count();
      }

      ///<summary>The CPUs the process may run on: its <c>Cpus_allowed_list</c>, such as <c>0-3,8-11</c>.</summary>
      static IEnumerable<int> CpusTheProcessMayRunOn() =>
         File.ReadLines(TheProcessesStatus)
             .Single(it => it.StartsWith(CpusAllowedList, StringComparison.Ordinal))[CpusAllowedList.Length..]
             .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
             .SelectMany(CpusIn);

      ///<summary>The CPUs of one entry of a CPU list: a CPU, such as <c>8</c>, or a range of them, such as <c>8-11</c>.</summary>
      static IEnumerable<int> CpusIn(string entry)
      {
         var bounds = entry.Split('-');
         var first = int.Parse(bounds[0], CultureInfo.InvariantCulture);
         var last = int.Parse(bounds[^1], CultureInfo.InvariantCulture);
         return Enumerable.Range(first, last - first + 1);
      }

      ///<summary>The list of the CPUs of the core <paramref name="cpu"/> is on, which is the same for each of them, from the first of<br/>
      /// <see cref="ListsOfTheCpusOfACore"/> the kernel gives. Null if it gives neither.</summary>
      static string? CpusOfTheCoreOf(int cpu)
      {
         var topology = $"/sys/devices/system/cpu/cpu{cpu.ToString(CultureInfo.InvariantCulture)}/topology";
         return ListsOfTheCpusOfACore.Select(it => Path.Combine(topology, it))
                                     .Where(File.Exists)
                                     .Select(it => File.ReadAllText(it).Trim())
                                     .FirstOrDefault();
      }
   }
}
