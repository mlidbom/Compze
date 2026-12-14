using System.Diagnostics;
using Compze.DbPool;
using Compze.Internals.SystemCE;
using Compze.Internals.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging._private.Routing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce.SenderAndReceiver;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>Measures how many exactly-once tessages a Sender gets through to a Receiver's handler a second, and how long one<br/>
/// tessage takes on its own, by the most tessages the Sender's delivery stream delivers in one exchange and by how the<br/>
/// databases commit: each fact is one round, and writes what it measured as one line of the test's output. It limits nothing.</summary>
//wip: Measures the prototype of the design study src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md,
//   which holds what it measured. Not for main as it is.
public class DeliveryInBatchesThroughputMeasurements : UniversalTestBase
{
   readonly List<SenderAndReceiver> _pairs = [];

   [PCT] public Task OneAfterAnother__batches_of_1__Full() => MeasureThroughputAsync(mostInABatch: 1, CommitDurability.Full, unitsOfWorkAtOnce: 1);
   [PCT] public Task OneAfterAnother__batches_of_100__Full() => MeasureThroughputAsync(mostInABatch: 100, CommitDurability.Full, unitsOfWorkAtOnce: 1);
   [PCT] public Task TenAtOnce__batches_of_1__Full() => MeasureThroughputAsync(mostInABatch: 1, CommitDurability.Full, unitsOfWorkAtOnce: 10);
   [PCT] public Task TenAtOnce__batches_of_100__Full() => MeasureThroughputAsync(mostInABatch: 100, CommitDurability.Full, unitsOfWorkAtOnce: 10);
   [PCT] public Task TenAtOnce__None__batches_of_1__Full() => MeasureThroughputAsync(mostInABatch: 1, CommitDurability.Full, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task TenAtOnce__None__batches_of_10__Full() => MeasureThroughputAsync(mostInABatch: 10, CommitDurability.Full, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task TenAtOnce__None__batches_of_100__Full() => MeasureThroughputAsync(mostInABatch: 100, CommitDurability.Full, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task TenAtOnce__None__batches_of_1000__Full() => MeasureThroughputAsync(mostInABatch: 1000, CommitDurability.Full, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task FourPairs__batches_of_1__Full() => MeasureThroughputAsync(mostInABatch: 1, CommitDurability.Full, unitsOfWorkAtOnce: 1, pairs: 4);
   [PCT] public Task FourPairs__batches_of_100__Full() => MeasureThroughputAsync(mostInABatch: 100, CommitDurability.Full, unitsOfWorkAtOnce: 1, pairs: 4);

   [PCT] public Task OneAfterAnother__batches_of_1__Delayed() => MeasureThroughputAsync(mostInABatch: 1, CommitDurability.Delayed, unitsOfWorkAtOnce: 1);
   [PCT] public Task OneAfterAnother__batches_of_100__Delayed() => MeasureThroughputAsync(mostInABatch: 100, CommitDurability.Delayed, unitsOfWorkAtOnce: 1);
   [PCT] public Task TenAtOnce__None__batches_of_1__Delayed() => MeasureThroughputAsync(mostInABatch: 1, CommitDurability.Delayed, unitsOfWorkAtOnce: 10, HandlingOrder.None);
   [PCT] public Task TenAtOnce__None__batches_of_100__Delayed() => MeasureThroughputAsync(mostInABatch: 100, CommitDurability.Delayed, unitsOfWorkAtOnce: 10, HandlingOrder.None);

   [PCT] public Task Backlog__None__batches_of_1__Full() => MeasureABacklogAsync(mostInABatch: 1, CommitDurability.Full);
   [PCT] public Task Backlog__None__batches_of_100__Full() => MeasureABacklogAsync(mostInABatch: 100, CommitDurability.Full);
   [PCT] public Task Backlog__None__batches_of_1__Delayed() => MeasureABacklogAsync(mostInABatch: 1, CommitDurability.Delayed);
   [PCT] public Task Backlog__None__batches_of_100__Delayed() => MeasureABacklogAsync(mostInABatch: 100, CommitDurability.Delayed);

   [PCT] public Task Alone__batches_of_1__Full() => MeasureLatencyAsync(mostInABatch: 1, CommitDurability.Full);
   [PCT] public Task Alone__batches_of_100__Full() => MeasureLatencyAsync(mostInABatch: 100, CommitDurability.Full);
   [PCT] public Task Alone__batches_of_1__Delayed() => MeasureLatencyAsync(mostInABatch: 1, CommitDurability.Delayed);
   [PCT] public Task Alone__batches_of_100__Delayed() => MeasureLatencyAsync(mostInABatch: 100, CommitDurability.Delayed);

   async Task MeasureThroughputAsync(int mostInABatch, CommitDurability durability, int unitsOfWorkAtOnce, HandlingOrder receiversHandlingOrder = HandlingOrder.AsAdmitted, int pairs = 1)
   {
      await StartAsync(mostInABatch, durability, receiversHandlingOrder, pairs);
      var tessagesEach = TessagesForARoundOfAFewSeconds() / unitsOfWorkAtOnce * unitsOfWorkAtOnce;

      await TransmitAndAwaitTheirHandlingAsync(unitsOfWorkAtOnce); //Warmup
      WipDeliveryInBatches.TakeTheCounts();

      var stopwatch = Stopwatch.StartNew();
      var published = (await TransmitAndAwaitTheirHandlingAsync(tessagesEach)).Max();
      stopwatch.Stop();
      var (batches, delivered) = WipDeliveryInBatches.TakeTheCounts();

      var tessages = tessagesEach * pairs;
      Report($"throughput|{durability}|handling {receiversHandlingOrder}|units of work at once {unitsOfWorkAtOnce}|pairs {pairs}|most in a batch {mostInABatch}|{tessages} tevents"
           + $"|published in {published.TotalMilliseconds:F0} ms|handled in {stopwatch.Elapsed.TotalMilliseconds:F0} ms|published a second {tessages / published.TotalSeconds:F0}|handled a second {tessages / stopwatch.Elapsed.TotalSeconds:F0}"
           + $"|batches {batches}|tessages a batch {(batches == 0 ? 0 : (double)delivered / batches):F1}");
      return;

      async Task<TimeSpan[]> TransmitAndAwaitTheirHandlingAsync(int count) =>
         await Task.WhenAll(_pairs.Select(it => it.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, count, unitsOfWorkAtOnce)));

      //Sized so that a round takes a few seconds one tessage at a time, and more than one in batches.
      int TessagesForARoundOfAFewSeconds() => TestEnv.SqlLayer.ValueFor(mySql: durability == CommitDurability.Full ? 300 : 1500, pgSql: 1500, msSql: 1500) / pairs;
   }

   ///<summary>One unit of work publishes a backlog of tevents, all waiting for the delivery stream at once, as they wait when a<br/>
   /// receiver comes back. The Receiver's handlers give up their place in the handling order, so that handling them limits as little<br/>
   /// as it can.</summary>
   async Task MeasureABacklogAsync(int mostInABatch, CommitDurability durability)
   {
      var tevents = TestEnv.SqlLayer.ValueFor(mySql: durability == CommitDurability.Full ? 300 : 1000, pgSql: 1000, msSql: 1000);
      await StartAsync(mostInABatch, durability, HandlingOrder.None, pairs: 1);
      var pair = _pairs.Single();
      await pair.PublishInOneUnitOfWorkAndAwaitTheirHandlingAsync(10); //Warmup
      WipDeliveryInBatches.TakeTheCounts();

      var stopwatch = Stopwatch.StartNew();
      var published = await pair.PublishInOneUnitOfWorkAndAwaitTheirHandlingAsync(tevents);
      stopwatch.Stop();
      var (batches, delivered) = WipDeliveryInBatches.TakeTheCounts();
      var afterTheCommit = stopwatch.Elapsed - published;
      Report($"backlog|{durability}|handling None|most in a batch {mostInABatch}|{tevents} tevents published in one unit of work|published in {published.TotalMilliseconds:F0} ms"
           + $"|handled {afterTheCommit.TotalMilliseconds:F0} ms after its commit|handled a second after its commit {tevents / afterTheCommit.TotalSeconds:F0}|batches {batches}|tessages a batch {(batches == 0 ? 0 : (double)delivered / batches):F1}");
   }

   async Task MeasureLatencyAsync(int mostInABatch, CommitDurability durability)
   {
      const int Tessages = 50;
      await StartAsync(mostInABatch, durability, HandlingOrder.AsAdmitted, pairs: 1);
      var pair = _pairs.Single();
      await pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages: 5, unitsOfWorkAtOnce: 1); //Warmup

      var latencies = new List<double>();
      for(var index = 0; index < Tessages; index++)
      {
         var stopwatch = Stopwatch.StartNew();
         await pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages: 1, unitsOfWorkAtOnce: 1);
         latencies.Add(stopwatch.Elapsed.TotalMilliseconds);
      }
      latencies.Sort();
      Report($"latency|{durability}|most in a batch {mostInABatch}|{Tessages} tevents, each published once the one before it was handled|median {latencies[Tessages / 2]:F2} ms|mean {latencies.Average():F2} ms|90th percentile {latencies[Tessages * 9 / 10]:F2} ms");
   }

   async Task StartAsync(int mostInABatch, CommitDurability durability, HandlingOrder receiversHandlingOrder, int pairs)
   {
      if(CompzeEnvironment.IsGithubAction) Assert.Skip("A measurement on this machine's servers: CI's DbPool service lends no databases of a chosen durability.");
      WipDeliveryInBatches.MostTessagesInABatch = mostInABatch;
      for(var index = 0; index < pairs; index++) _pairs.Add(new SenderAndReceiver(receiversHandlingOrder, durability));
      await Task.WhenAll(_pairs.Select(it => it.StartAsync()));
   }

   static void Report(string measured) => TestContext.Current.TestOutputHelper!.WriteLine($"MEASURED|{TestEnv.SqlLayer}|{measured}");

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var pair in _pairs) await pair.DisposeAsync();
      WipDeliveryInBatches.MostTessagesInABatch = 100;
   }
}
