using BenchmarkDotNet.Running;

namespace Compze.Tests.Benchmarks;

///<summary>
/// Runs BenchmarkDotNet benchmarks of Compze's code: what an operation costs in time and in allocated memory, measured precisely enough<br/>
/// to compare two versions of code that takes nanoseconds. Run it in Release, choosing the benchmarks by name:<br/>
/// <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *SnapshotSerializerAlone*</c>. Without a filter it asks<br/>
/// which to run. BenchmarkDotNet's own arguments choose the job, such as <c>--job short</c> for a quick run.
///</summary>
///<remarks>
/// Every job runs in this process, not in one BenchmarkDotNet builds for it: this program adds <c>--inProcess</c> to the arguments.<br/>
/// BenchmarkDotNet 0.15.8, the latest release on 2026-11-24, doesn't recognize .NET 11, and fails validating a benchmark it would build<br/>
/// a project for. A run in this process measures the same code under the same JIT, with less isolation from what ran before it in the<br/>
/// process.
///</remarks>
static class Program
{
   static void Main(string[] args) => BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run([..args, "--inProcess"]);
}
