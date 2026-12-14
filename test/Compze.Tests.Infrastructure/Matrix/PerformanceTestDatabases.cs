using Compze.DbPool;
using Compze.Internals.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>The databases of a performance test: how their commits wait for the disk.</summary>
public static class PerformanceTestDatabases
{
   //review-naming: PerformanceTestDatabases and its CommitDurability, chosen by Claude, 2026-12-14.

   ///<summary>As production's commit, <see cref="CommitDurability.Full"/>, when the test's timings are asserted, so that it measures what<br/>
   /// production would see: a test server set up for speed commits without waiting for the disk. As the test servers are set up when it runs<br/>
   /// as a stress test only, with no timing asserted, as in CI and <c>C-Test</c> by default: see <see cref="TestEnv.PerformanceTestsAssertTheirTimings"/>.</summary>
   public static CommitDurability CommitDurability => TestEnv.PerformanceTestsAssertTheirTimings ? CommitDurability.Full : CommitDurability.AsTheServerIs;
}
