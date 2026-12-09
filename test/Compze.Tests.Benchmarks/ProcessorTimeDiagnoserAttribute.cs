using BenchmarkDotNet.Configs;

namespace Compze.Tests.Benchmarks;

///<summary>Adds <see cref="ProcessorTimeDiagnoser"/>'s column, the processor time each operation cost, to the benchmark class it is declared on.</summary>
[AttributeUsage(AttributeTargets.Class)]
sealed class ProcessorTimeDiagnoserAttribute : Attribute, IConfigSource
{
   public IConfig Config { get; } = ManualConfig.CreateEmpty().AddDiagnoser(ProcessorTimeDiagnoser.Default);
}
