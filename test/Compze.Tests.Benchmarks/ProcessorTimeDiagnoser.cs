using System.Diagnostics;
using BenchmarkDotNet.Analysers;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Validators;

namespace Compze.Tests.Benchmarks;

///<summary>A BenchmarkDotNet diagnoser that adds a column of the processor time each operation of a benchmark cost, on every thread of the<br/>
/// process together: what the operation's work and the threads it starts cost the machine, beside the time it took, which BenchmarkDotNet<br/>
/// measures. Declared on a benchmark class with <see cref="ProcessorTimeDiagnoserAttribute"/>.</summary>
///<remarks>Work handed to other threads can take less time than it costs the machine: an operation that starts threads, or wakes them, pays<br/>
/// for that in processor time even where it shortens the operation. A process that runs much at once, such as a test run, pays more for it<br/>
/// than a quiet benchmark process measures, so what this column shows is the least it costs.</remarks>
///<remarks>It reads the process's processor time (<see cref="Process.TotalProcessorTime"/>, user and kernel) as the actual iterations begin and<br/>
/// end, and divides what they took by their operations. So it counts, as part of each operation, what else the process did meanwhile, such<br/>
/// as BenchmarkDotNet's bookkeeping between iterations, the garbage collector, and an iteration's setup and cleanup. It measures the process<br/>
/// it runs in, so only benchmarks that run in this process, as <see cref="Program"/> runs every one, are measured.</remarks>
sealed class ProcessorTimeDiagnoser : IDiagnoser
{
   internal static readonly ProcessorTimeDiagnoser Default = new();

   TimeSpan _processorTimeAsTheActualIterationsBegan;
   TimeSpan _processorTimeOfTheActualIterations;

   ProcessorTimeDiagnoser() {}

   public IEnumerable<string> Ids => ["ProcessorTime"];
   public IEnumerable<IExporter> Exporters => [];
   public IEnumerable<IAnalyser> Analysers => [];

   public RunMode GetRunMode(BenchmarkCase benchmarkCase) => RunMode.NoOverhead;

   public void Handle(HostSignal signal, DiagnoserActionParameters parameters)
   {
      if(signal == HostSignal.BeforeActualRun) _processorTimeAsTheActualIterationsBegan = ProcessorTimeOfThisProcess();
      else if(signal == HostSignal.AfterActualRun) _processorTimeOfTheActualIterations = ProcessorTimeOfThisProcess() - _processorTimeAsTheActualIterationsBegan;
   }

   public IEnumerable<Metric> ProcessResults(DiagnoserResults results)
   {
      var operations = results.Measurements.Where(it => it is { IterationMode: IterationMode.Workload, IterationStage: IterationStage.Actual }).Sum(it => it.Operations);
      yield return new Metric(ProcessorTimePerOperation.Descriptor, _processorTimeOfTheActualIterations.TotalNanoseconds / operations);
   }

   public void DisplayResults(ILogger logger) {}

   public IEnumerable<ValidationError> Validate(ValidationParameters validationParameters) => [];

   static TimeSpan ProcessorTimeOfThisProcess()
   {
      using var process = Process.GetCurrentProcess();
      return process.TotalProcessorTime;
   }

   ///<summary>The column's heading, legend and unit.</summary>
   sealed class ProcessorTimePerOperation : IMetricDescriptor
   {
      internal static readonly ProcessorTimePerOperation Descriptor = new();

      public string Id => "ProcessorTimePerOperation";
      public string DisplayName => "Processor time";
      public string Legend => "Processor time per operation, on every thread of the process together, user and kernel";
      public string NumberFormat => "N1";
      public UnitType UnitType => UnitType.Time;
      public string Unit => "ns";
      public bool TheGreaterTheBetter => false;
      public int PriorityInCategory => 0;
      public bool GetIsAvailable(Metric metric) => true;
   }
}
