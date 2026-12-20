using Compze.DbPool;
using Compze.Internals.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>The databases of a performance test: how their commits wait for the disk.</summary>
public static class PerformanceTestDatabases
{
   //review-naming: PerformanceTestDatabases and its CommitDurability, chosen by Claude, 2026-12-14.

   ///<summary>As production's commit, <see cref="CommitDurability.Full"/>, when the test's timings are asserted, so that it measures what<br/>
   /// production would see. <see cref="CommitDurability.Fastest"/>, as every other test, when it runs as a stress test only, with no timing<br/>
   /// asserted, as in CI and <c>C-Test</c> by default: see <see cref="TestEnv.PerformanceTimingAssertionsEnabled"/>.</summary>
   public static CommitDurability CommitDurability => TestEnv.PerformanceTimingAssertionsEnabled ? CommitDurability.Full : CommitDurability.Fastest;
}
