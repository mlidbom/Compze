using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Compze.Internals.Testing.Performance;
using Compze.Internals.SystemCE;
using Compze.SystemCE;

namespace Compze.Internals.Testing;

///<summary>TestEnvironment class. Shortened name since it is referenced statically and has nested types</summary>
public static class TestEnv
{
    ///<summary>if we are running instrumented, returns the original multiplied by <paramref name="instrumented"/>, if we are running unoptimized, returns the original multiplied by <paramref name="instrumented"/>, otherwise returns the original</summary>
   public static TimeSpan EnvMultiply(this TimeSpan original, double instrumented = 1.0, double unoptimized = 1.0) =>
      original * EnvFactor(instrumented: instrumented, unoptimized: unoptimized);

   public static int EnvDivide(this int original, double instrumented = 1.0, double unoptimized = 1.0) =>
      (int)(original / EnvFactor(instrumented: instrumented, unoptimized: unoptimized));

   static double EnvFactor(double instrumented = 1.0, double unoptimized = 1.0)
   {
      // ReSharper disable once CompareOfFloatsByEqualityOperator
      if(Performance.IsInstrumented && instrumented != 1.0)
      {
         //ConsoleCE.WriteLine($"Adjusting by {instrumented} for Instrumented Code");
         return instrumented;
      }

      if(Performance.AreOptimizationsDisabled)
      {
         //ConsoleCE.WriteLine($"Adjusting by {unoptimized} for UnOptimized Code");
         return unoptimized;
      }

      //ConsoleCE.WriteLine("Code is optimized. No adjustment made");
      return 1.0;
   }

   ///<summary>Whether performance tests assert their timings: not when they run as stress tests only, as in CI and <c>C-Test</c> by default,<br/>
   /// which the environment variable <c>COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY</c> says.</summary>
   public static bool PerformanceTestsAssertTheirTimings => !Performance.StressTestOnly;

#pragma warning disable CA1724 // Type names should not match namespaces
   internal static class Performance
#pragma warning restore CA1724 // Type names should not match namespaces
   {
      public static readonly bool AreOptimizationsDisabled = typeof(TestEnv).Assembly.GetCustomAttribute<DebuggableAttribute>()!.IsJITOptimizerDisabled;

      public static readonly bool IsInstrumented = CheckIfInstrumented();
      static bool CheckIfInstrumented()
      {
         var time = StopwatchCE.TimeExecution(action: () =>
                                              {
                                                 for(var i = 0; i < 100; i++)
                                                 {
                                                    // ReSharper disable once UnusedVariable
                                                    var something = i;
                                                 }
                                              },
                                              iterations: 500);

         // ReSharper disable once ConvertIfStatementToReturnStatement. We need the line coverage information
         // ReSharper disable once ConvertIfStatementToReturnStatement
         if (time.Total > 1.Milliseconds())
            return true;
         else
            return false;
      }

      static readonly double MachineSlowness = DetectEnvironmentPerformanceAdjustment();
      const string MachineSlownessEnvironmentVariable = "COMPOSABLE_MACHINE_SLOWNESS";
      static double DetectEnvironmentPerformanceAdjustment()
      {
         var environmentOverride = Environment.GetEnvironmentVariable(MachineSlownessEnvironmentVariable);
         if(environmentOverride != null)
         {
            if(!double.TryParseInvariant(environmentOverride, NumberStyles.Any, out var adjustment)) throw new Exception($"Environment variable has invalid value: {MachineSlownessEnvironmentVariable}. It should be parsable as a double.");

            return adjustment;
         }

         return 1.0;
      }

      public static readonly bool StressTestOnly = IsStressTestOnlyMode();
      const string StressTestOnlyEnvironmentVariable = "COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY";
      static bool IsStressTestOnlyMode()
      {
         var environmentOverride = Environment.GetEnvironmentVariable(StressTestOnlyEnvironmentVariable);
         return environmentOverride.EqualsOrdinalIgnoreCase("true");
      }

      public static TimeSpan? AdjustForMachineSlowness(TimeSpan? timespan) => timespan?.MultiplyBy(MachineSlowness);
      public static void LogPerformanceTestConfiguration()
      {
         if(StressTestOnly) Console.WriteLine($"Performance tests running in stress-test-only mode (timing assertions disabled) via environment variable {StressTestOnlyEnvironmentVariable}");
         // ReSharper disable once CompareOfFloatsByEqualityOperator
         else if(MachineSlowness != 1.0) Console.WriteLine($"Adjusting allowed execution time with value {MachineSlowness} from environment variable {MachineSlownessEnvironmentVariable}");
      }
   }
}
