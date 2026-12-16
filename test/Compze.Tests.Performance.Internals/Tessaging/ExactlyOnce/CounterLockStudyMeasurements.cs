using System.Diagnostics;
using System.Reflection;
using Compze.DbPool;
using Compze.Internals.SystemBX;
using Compze.Internals.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce.SenderAndReceiver;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>Measures, for the counter-lock study, how many exactly-once tevents a Sender gets through to a Receiver's handler a second,<br/>
/// how many it publishes a second meanwhile, and how long one tevent takes on its own, by how the databases commit. Each fact is<br/>
/// one round, and writes what it measured as one line of the test's output. It limits nothing.</summary>
///<remarks>The same class runs on main, on the prototype of delivery in batches, and on the counter-lock study's prototype, so that<br/>
/// the three are measured alike. Where the build has the batching prototype's counts, each line has the tessages a batch.</remarks>
//wip: measures the prototype of the design study src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md,
//   which holds what it measured. Not for main.
public class CounterLockStudyMeasurements : UniversalTestBase
{
   readonly List<SenderAndReceiver> _pairs = [];

   [PCT] public Task OneAfterAnother__Full() => MeasureThroughputAsync(CommitDurability.Full, unitsOfWorkAtOnce: 1);
   [PCT] public Task TenAtOnce__Full() => MeasureThroughputAsync(CommitDurability.Full, unitsOfWorkAtOnce: 10);
   [PCT] public Task TenAtOnce__None__Full() => MeasureThroughputAsync(CommitDurability.Full, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task FourPairs__Full() => MeasureThroughputAsync(CommitDurability.Full, unitsOfWorkAtOnce: 1, pairs: 4);
   [PCT] public Task Alone__Full() => MeasureLatencyAsync(CommitDurability.Full);

   [PCT] public Task OneAfterAnother__Fastest() => MeasureThroughputAsync(CommitDurability.Fastest, unitsOfWorkAtOnce: 1);
   [PCT] public Task TenAtOnce__Fastest() => MeasureThroughputAsync(CommitDurability.Fastest, unitsOfWorkAtOnce: 10);
   [PCT] public Task TenAtOnce__None__Fastest() => MeasureThroughputAsync(CommitDurability.Fastest, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task FourPairs__Fastest() => MeasureThroughputAsync(CommitDurability.Fastest, unitsOfWorkAtOnce: 1, pairs: 4);
   [PCT] public Task Alone__Fastest() => MeasureLatencyAsync(CommitDurability.Fastest);

   async Task MeasureThroughputAsync(CommitDurability durability, int unitsOfWorkAtOnce, HandlingOrder receiversHandlingOrder = HandlingOrder.AsAdmitted, int pairs = 1)
   {
      await StartAsync(durability, receiversHandlingOrder, pairs);
      var tessagesEach = TessagesForARoundOfAFewSeconds() / unitsOfWorkAtOnce * unitsOfWorkAtOnce;

      //A tenth of the round first, so that each fact is measured warm: the facts run in an order of xUnit's that differs between
      //builds, and the first in a process measured up to a third slower.
      await TransmitAndAwaitTheirHandlingAsync(tessagesEach / 10 / unitsOfWorkAtOnce * unitsOfWorkAtOnce);
      TheBatchCounts.Take();

      var gcPausedBefore = GC.GetTotalPauseDuration();
      var gcsBefore = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
      var stopwatch = Stopwatch.StartNew();
      var published = (await TransmitAndAwaitTheirHandlingAsync(tessagesEach)).Max();
      stopwatch.Stop();
      var gcPaused = GC.GetTotalPauseDuration() - gcPausedBefore;
      var gcs = $"{GC.CollectionCount(0) - gcsBefore.Item1}/{GC.CollectionCount(1) - gcsBefore.Item2}/{GC.CollectionCount(2) - gcsBefore.Item3}";
      var (batches, delivered) = TheBatchCounts.Take();

      var tessages = tessagesEach * pairs;
      Report($"throughput|{durability}|handling {receiversHandlingOrder}|units of work at once {unitsOfWorkAtOnce}|pairs {pairs}|{tessages} tevents"
           + $"|published in {published.TotalMilliseconds:F0} ms|handled in {stopwatch.Elapsed.TotalMilliseconds:F0} ms|published a second {tessages / published.TotalSeconds:F0}|handled a second {tessages / stopwatch.Elapsed.TotalSeconds:F0}"
           + $"|batches {batches}|tessages a batch {(batches == 0 ? 0 : (double)delivered / batches):F1}|GC paused {gcPaused.TotalMilliseconds:F0} ms|GCs 0/1/2 {gcs}");
      return;

      //Each pair's units of work at once are started together and awaited together, as the throughput test does.
      async Task<TimeSpan[]> TransmitAndAwaitTheirHandlingAsync(int count) =>
         await Task.WhenAll(_pairs.Select(it => it.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, count, unitsOfWorkAtOnce)));

      //Sized so that a round takes a few seconds on main, which is the slowest of the three.
      int TessagesForARoundOfAFewSeconds() => TestEnv.SqlLayer.ValueFor(mySql: durability == CommitDurability.Full ? 600 : 2000, pgSql: 2000, msSql: 2000) / pairs;
   }

   async Task MeasureLatencyAsync(CommitDurability durability)
   {
      const int Tessages = 50;
      await StartAsync(durability, HandlingOrder.AsAdmitted, pairs: 1);
      var pair = _pairs.Single();
      await pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages: 20, unitsOfWorkAtOnce: 1); //Warmup

      var latencies = new List<double>();
      for(var index = 0; index < Tessages; index++)
      {
         var stopwatch = Stopwatch.StartNew();
         await pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages: 1, unitsOfWorkAtOnce: 1);
         latencies.Add(stopwatch.Elapsed.TotalMilliseconds);
      }
      latencies.Sort();
      Report($"latency|{durability}|{Tessages} tevents, each published once the one before it was handled|median {latencies[Tessages / 2]:F2} ms|mean {latencies.Average():F2} ms|90th percentile {latencies[Tessages * 9 / 10]:F2} ms");
   }

   async Task StartAsync(CommitDurability durability, HandlingOrder receiversHandlingOrder, int pairs)
   {
      if(CompzeEnvironment.IsGithubAction) Assert.Skip("A measurement on this machine's servers: CI's DbPool service lends no databases of a chosen durability.");
      for(var index = 0; index < pairs; index++) _pairs.Add(new SenderAndReceiver(receiversHandlingOrder, durability));
      await Task.WhenAll(_pairs.Select(it => it.StartAsync()));
      if(!_processIsWarm) await WarmUpTheProcessAsync();
   }

   ///<summary>Whether a fact in this process has warmed it up: <see cref="WarmUpTheProcessAsync"/>.</summary>
   static bool _processIsWarm;

   ///<summary>Has the first pair transmit a round of tevents before the first fact in the process measures anything: the facts run in an<br/>
   /// order of xUnit's that differs between builds, and the first in a process measured its receiver's tries up to a third slower,<br/>
   /// a tenth of a round of warmup or not, as the runtime still compiled the code it runs.</summary>
   async Task WarmUpTheProcessAsync()
   {
      await _pairs[0].TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages: 1000, unitsOfWorkAtOnce: 10);
      _processIsWarm = true;
   }

   static void Report(string measured) => TestContext.Current.TestOutputHelper!.WriteLine($"MEASURED|{TestEnv.SqlLayer}|{measured}");

   ///<summary>The batching prototype's counts of batches and the tessages they delivered, read by reflection, since main has none.</summary>
   static class TheBatchCounts
   {
      static readonly MethodInfo? TakeTheCounts = AppDomain.CurrentDomain.GetAssemblies()
                                                           .Select(it => it.GetType("Compze.Tessaging._private.Routing.WipDeliveryInBatches"))
                                                           .FirstOrDefault(it => it != null)
                                                          ?.GetMethod("TakeTheCounts", BindingFlags.Static | BindingFlags.NonPublic);

      internal static (long Batches, long Tessages) Take() => TakeTheCounts?.Invoke(null, null) is ValueTuple<long, long> counts ? counts : (0, 0);
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var pair in _pairs) await pair.DisposeAsync();
   }
}
