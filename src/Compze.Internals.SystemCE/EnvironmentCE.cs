using Compze.Internals.SystemCE._private;

namespace Compze.Internals.SystemCE;

///<summary>What .NET's <see cref="Environment"/> doesn't tell: how many physical processor cores the process can run on.</summary>
public static class EnvironmentCE
{
   extension(Environment)
   {
      ///<summary>The number of physical processor cores available to the current process: as <see cref="Environment.ProcessorCount"/>, but<br/>
      /// counting each core once, however many hardware threads it runs. A processor with hyperthreading, or another kind of simultaneous<br/>
      /// multithreading, runs two hardware threads on each core, and <see cref="Environment.ProcessorCount"/> counts both.</summary>
      ///<remarks>The two hardware threads of a core share its execution units and caches, so work that keeps a core busy, such as<br/>
      /// deserializing, gains little from the second one, and filling it takes what slack the machine has from everything else running on<br/>
      /// it. So this, rather than <see cref="Environment.ProcessorCount"/>, is usually the number of threads to split such work over.</remarks>
      ///<remarks>Counts the cores with a hardware thread the process may run on, and never more than <see cref="Environment.ProcessorCount"/>,<br/>
      /// which also counts a limit on the process's share of the processors, such as a container's. Read from the operating system once, as<br/>
      /// <see cref="Environment.ProcessorCount"/> is: on Windows from GetLogicalProcessorInformationEx, on Linux from the processor topology<br/>
      /// under /sys, and on macOS from the sysctl hw.physicalcpu. On another operating system, or a Linux without the topology under /sys,<br/>
      /// it is <see cref="Environment.ProcessorCount"/>.</remarks>
      public static int PhysicalCoreCount => PhysicalProcessorCores.Count;
   }
}
