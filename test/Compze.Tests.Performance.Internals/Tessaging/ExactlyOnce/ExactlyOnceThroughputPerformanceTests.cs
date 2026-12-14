using Compze.Internals.Testing;
using Compze.Internals.Testing.Performance;
using Compze.Internals.SystemCE;
using Compze.SystemCE;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce.SenderAndReceiver;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>How many exactly-once tessages a Sender gets through to a Receiver's handler a second: each fact times as many<br/>
/// tessages as its limit allows half a second for, from the first transmission through the Receiver's handling of the last,<br/>
/// with the endpoints' start and stop outside the clock. Each tessage is transmitted in a unit of work of its own.</summary>
public class ExactlyOnceThroughputPerformanceTests : UniversalTestBase
{
   readonly List<SenderAndReceiver> _sendersAndReceivers = [];

   [PCT] public async Task OneAfterAnother_publishes_exactly_once_tevents_through_to_the_remote_handler_at_1_a_second() =>
      await RunScenarioAsync(TessageKind.Tevent, unitsOfWorkAtOnce: 1, atLeastASecond: TestEnv.SqlLayer.ValueFor(mySql: 25, pgSql: 600, msSql: 500));

   [PCT] public async Task TenAtOnce_publish_exactly_once_tevents_through_to_the_remote_handler_at_1_a_second() =>
      await RunScenarioAsync(TessageKind.Tevent, unitsOfWorkAtOnce: 10, atLeastASecond: TestEnv.SqlLayer.ValueFor(mySql: 35, pgSql: 500, msSql: 550));

   [PCT] public async Task TenAtOnce_publish_exactly_once_tevents_through_to_a_remote_handler_that_gives_up_its_handling_order_at_1_a_second() =>
      await RunScenarioAsync(TessageKind.Tevent, unitsOfWorkAtOnce: 10, atLeastASecond: TestEnv.SqlLayer.ValueFor(mySql: 35, pgSql: 550, msSql: 550), receiversHandlingOrder: HandlingOrder.None);

   [PCT] public async Task OneAfterAnother_sends_exactly_once_tommands_through_to_the_remote_handler_at_1_a_second() =>
      await RunScenarioAsync(TessageKind.Tommand, unitsOfWorkAtOnce: 1, atLeastASecond: TestEnv.SqlLayer.ValueFor(mySql: 30, pgSql: 650, msSql: 550));

   [PCT] public async Task FourPairsAtOnce_each_publish_exactly_once_tevents_one_after_another_through_to_their_remote_handler_at_1_a_second_in_all() =>
      await RunScenarioAsync(TessageKind.Tevent, unitsOfWorkAtOnce: 1, atLeastASecond: TestEnv.SqlLayer.ValueFor(mySql: 100, pgSql: 2200, msSql: 1900), pairs: 4);

   ///<summary>Times the tessages that the limit, <paramref name="atLeastASecond"/>, allows half a second for, through to their<br/>
   /// handling, after a warmup of one tessage in each of the units of work at once.</summary>
   async Task RunScenarioAsync(TessageKind kind, int unitsOfWorkAtOnce, int atLeastASecond, int pairs = 1, HandlingOrder receiversHandlingOrder = HandlingOrder.AsAdmitted)
   {
      var tessagesPerPair = Math.Max(1, (int)Math.Ceiling(atLeastASecond * 0.5 / pairs / unitsOfWorkAtOnce)) * unitsOfWorkAtOnce;
      var tessages = tessagesPerPair * pairs;
      var maxTotal = TimeSpan.FromSeconds((double)tessages / atLeastASecond);

      _sendersAndReceivers.AddRange(1.Through(pairs).Select(_ => new SenderAndReceiver(receiversHandlingOrder)));
      await Task.WhenAll(_sendersAndReceivers.Select(it => it.StartAsync()));

      //ncrunch: no coverage end

      await TransmitAndAwaitTheirHandlingAsync(unitsOfWorkAtOnce); //Warmup

      var summary = await TimeAsserter.ExecuteAsync(() => TransmitAndAwaitTheirHandlingAsync(tessagesPerPair),
                                                    maxTotal: maxTotal,
                                                    description: $"{tessages} exactly-once {kind}s through {pairs} {pairs.Pluralize("pair")} of endpoints, {unitsOfWorkAtOnce} {unitsOfWorkAtOnce.Pluralize("unit")} of work at once in each");
      TestContext.Current.TestOutputHelper!.WriteLine($"Exactly-once tessages handled a second: {tessages / summary.Total.TotalSeconds:F0}, {tessages} in {summary.Total.TotalMilliseconds:F0} ms, the limit {atLeastASecond} a second");
      return;

      //ncrunch: no coverage start
      async Task TransmitAndAwaitTheirHandlingAsync(int tessagesEach) =>
         await Task.WhenAll(_sendersAndReceivers.Select(it => it.TransmitAndAwaitTheirHandlingAsync(kind, tessagesEach, unitsOfWorkAtOnce)));
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var senderAndReceiver in _sendersAndReceivers) await senderAndReceiver.DisposeAsync();
   }
}
