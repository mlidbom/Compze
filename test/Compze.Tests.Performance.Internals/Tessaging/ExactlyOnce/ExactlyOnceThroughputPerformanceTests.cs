using Compze.Internals.Testing;
using Compze.Must;
using Compze.Internals.Testing.Performance;
using Compze.Internals.SystemBX;
using Compze.SystemBX;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce.SenderAndReceiver;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>How many exactly-once tessages a Sender gets through to a Receiver's handler a second. Each fact times the<br/>
/// tessages its limit allows half a second for, and at least 20 a pair, from the first transmission through the Receiver's<br/>
/// handling of the last, with the endpoints' start and stop outside the clock. Each tessage is transmitted in a unit of work of<br/>
/// its own. Each run writes the rate it measured to the test's output.</summary>
///<remarks>
/// The limits are about two thirds of what this machine got through when the facts were written, with the database servers<br/>
/// waiting for the disk at each commit, as production does. They are asserted only when<br/>
/// <c>COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY</c> is false.<br/>
/// Measured 2026-12-14 on Magnus's workstation: AMD Ryzen 9 9950X3D, 32 logical processors, Samsung 990 PRO NVMe; Debug build,<br/>
/// Microsoft DI, named pipes, against the machine's own servers through its DbPool service. Medians of 4 or 5 runs, each run<br/>
/// started while the processors were less than 30% busy with other work. Tessages a second:
/// <code>
///                                       MySQL 9.7          PostgreSQL 18      SQL Server 2025
///                                       disk  no disk      disk  no disk      disk  no disk
/// One after another, tevents              84      353       557      654       559      621
/// Ten at once, tevents                    79      412       588      695       463      622
/// Ten at once, HandlingOrder.Unordered         73      411       799      622       500      654
/// One after another, tommands             84      361       844      726       508      636
/// Four pairs at once, tevents, in all    265     1299      2059     2033      1864     2134
/// </code>
/// disk: each commit waits for the disk. MySQL with innodb_flush_log_at_trx_commit 1 and sync_binlog 1, PostgreSQL with<br/>
/// synchronous_commit on, SQL Server with delayed durability disabled.<br/>
/// no disk: as the suite ran the servers on this machine that day. MySQL with innodb_flush_log_at_trx_commit 2 and<br/>
/// sync_binlog 0, as on threadripper, PostgreSQL with synchronous_commit off, SQL Server's pool databases with delayed<br/>
/// durability forced. On PostgreSQL and SQL Server the two columns differ by less than the runs' spread.<br/>
/// TCP measured the same as named pipes, within the runs' spread.<br/>
/// Since 2026-12-14 the endpoints' databases commit as production's whenever the timings are asserted<br/>
/// (<see cref="PerformanceTestDatabases.CommitDurability"/>): on MySQL from a second server set up so, MySQL97Durable, as<br/>
/// DbPool's <c>C-Install-DurableMySqlServer</c> installs it. There, medians of 5 runs, each started while the processors were less<br/>
/// than 30% busy: one after another, tevents 79 and tommands 78; ten at once 77, and 78 with HandlingOrder.Unordered; four pairs at<br/>
/// once 233 in all. The disk column's, within its spread.
///</remarks>
public class ExactlyOnceThroughputPerformanceTests : UniversalTestBase
{
   readonly List<SenderAndReceiver> _sendersAndReceivers = [];

   [PCT] public async Task OneAfterAnother_publishes_exactly_once_tevents_through_to_the_remote_handler_at_60_a_second_on_MySql_and_360_on_PgSql_and_MsSql() =>
      await RunScenarioAsync(TessageKind.Tevent, concurrentUnitsOfWork: 1, minTessagesPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 60, pgSql: 360, msSql: 360));

   [PCT] public async Task TenAtOnce_publish_exactly_once_tevents_through_to_the_remote_handler_at_50_a_second_on_MySql_400_on_PgSql_and_320_on_MsSql() =>
      await RunScenarioAsync(TessageKind.Tevent, concurrentUnitsOfWork: 10, minTessagesPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 50, pgSql: 400, msSql: 320));

   //performance: On threadripper's durable MySQL this scenario measured 869 tevents a second on 2026-12-16 and about 235 on 2026-12-20,
   //   while PostgreSQL (2,302 and 2,243) and SQL Server (2,273 and 2,363) stayed the same. Not explained. On 2026-12-16 each scenario ran
   //   in a warmed-up process of its own, on 2026-12-20 all of them in one, and Compze.Tessaging changed in between. The outbox's cleanup
   //   isn't the cause: the runs without it measured the same. To tell a slower build from the way it was measured, run this scenario in a
   //   process of its own on builds from both days. The first numbers are in src/Compze.Tessaging/dev_docs/WIP/one-statement-per-batch.md
   //   at commit d5d3e3b525, the second in dev_docs/measurements/deleting-handled-tessages-at-once-or-keeping-them.md, section 1.
   [PCT] public async Task TenAtOnce_publish_exactly_once_tevents_through_to_an_unordered_remote_handler_at_50_a_second_on_MySql_400_on_PgSql_and_340_on_MsSql() =>
      await RunScenarioAsync(TessageKind.Tevent, concurrentUnitsOfWork: 10, minTessagesPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 50, pgSql: 400, msSql: 340), receiverHandlingOrder: HandlingOrder.Unordered);

   [PCT] public async Task OneAfterAnother_sends_exactly_once_tommands_through_to_the_remote_handler_at_60_a_second_on_MySql_480_on_PgSql_and_350_on_MsSql() =>
      await RunScenarioAsync(TessageKind.Tommand, concurrentUnitsOfWork: 1, minTessagesPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 60, pgSql: 480, msSql: 350));

   //MySQL's limit is 150, not two thirds of the 265 first measured: on MySQL97Durable four pairs measured 185 to 263 a second, 233 at the
   //median (2026-12-14), and 180 left a slow round no margin.
   [PCT] public async Task FourPairsAtOnce_each_publish_exactly_once_tevents_one_after_another_through_to_their_remote_handler_at_150_a_second_on_MySql_1_400_on_PgSql_and_1_300_on_MsSql_in_all() =>
      await RunScenarioAsync(TessageKind.Tevent, concurrentUnitsOfWork: 1, minTessagesPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 150, pgSql: 1400, msSql: 1300), pairs: 4);

   //A backlog is what delivery in batches gains most on. Its limits are about two thirds of the medians of 5 runs on Magnus's
   //workstation, 2026-12-14, against threadripper's servers, durable as production's: tevents handled a second from the commit, 721 on
   //MySql, 893 on PgSql and 514 on MsSql. Delivered one tessage at a time, as before delivery in batches, they measured 106, 381 and 270.
   [PCT] public async Task A_backlog_published_in_one_unit_of_work_goes_through_to_an_unordered_remote_handler_after_its_commit_at_480_a_second_on_MySql_600_on_PgSql_and_340_on_MsSql() =>
      await RunBacklogAsync(minTeventsPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 480, pgSql: 600, msSql: 340));

   //Order per key is what a receiver whose handlers take time gains most from: handled one at a time, a handler that takes 20 ms gets
   //through about 40 a second. Its limits are about two thirds of the medians of 5 runs on Magnus's workstation, 2026-12-18, against
   //its own servers, durable as production's: 392 on MySql, 815 on PgSql and 885 on MsSql.
   [PCT] public async Task TenAtOnce_publish_exactly_once_tevents_of_100_keys_through_to_a_remote_handler_that_takes_20_ms_in_order_per_key_at_260_a_second_on_MySql_540_on_PgSql_and_590_on_MsSql() =>
      await RunInOrderPerKeyAsync(minTeventsPerSecond: TestEnv.SqlLayer.ValueFor(mySql: 260, pgSql: 540, msSql: 590));

   ///<summary>How long the timed tessages take at exactly the fact's limit.</summary>
   const double TargetDurationSeconds = 0.5;

   ///<summary>The fewest tessages a pair transmits while timed, so that a slow engine's rate rests on more than a handful.</summary>
   const int MinTimedTessagesPerPair = 20;

   ///<summary>Times the tessages that the limit, <paramref name="minTessagesPerSecond"/>, allows <see cref="TargetDurationSeconds"/><br/>
   /// for, and at least <see cref="MinTimedTessagesPerPair"/> a pair, through to their handling, after a warmup of one tessage in<br/>
   /// each of the units of work at once.</summary>
   async Task RunScenarioAsync(TessageKind kind, int concurrentUnitsOfWork, int minTessagesPerSecond, int pairs = 1, HandlingOrder receiverHandlingOrder = HandlingOrder.Ordered)
   {
      var tessagesPerPair = (int)Math.Ceiling(Math.Max(MinTimedTessagesPerPair, minTessagesPerSecond * TargetDurationSeconds / pairs) / concurrentUnitsOfWork) * concurrentUnitsOfWork;
      var tessages = tessagesPerPair * pairs;
      var maxTotal = TimeSpan.FromSeconds((double)tessages / minTessagesPerSecond);

      _sendersAndReceivers.AddRange(1.Through(pairs).Select(_ => new SenderAndReceiver(receiverHandlingOrder)));
      await Task.WhenAll(_sendersAndReceivers.Select(it => it.StartAsync()));

      //ncrunch: no coverage end

      await TransmitAndAwaitHandlingAsync(concurrentUnitsOfWork); //Warmup

      var summary = await TimeAsserter.ExecuteAsync(() => TransmitAndAwaitHandlingAsync(tessagesPerPair),
                                                    maxTotal: maxTotal,
                                                    description: $"{tessages} exactly-once {kind}s through {pairs} {pairs.Pluralize("pair")} of endpoints, {concurrentUnitsOfWork} {concurrentUnitsOfWork.Pluralize("unit")} of work at once in each");
      TestContext.Current.TestOutputHelper!.WriteLine($"Exactly-once tessages handled a second: {tessages / summary.Total.TotalSeconds:F0}, {tessages} in {summary.Total.TotalMilliseconds:F0} ms, the limit {minTessagesPerSecond} a second");
      return;

      //ncrunch: no coverage start
      async Task TransmitAndAwaitHandlingAsync(int countPerPair) =>
         await Task.WhenAll(_sendersAndReceivers.Select(it => it.TransmitAndAwaitHandlingAsync(kind, countPerPair, concurrentUnitsOfWork)));
   }

   ///<summary>How many tevents a timed backlog holds: enough for its delivery stream to deliver several full batches.</summary>
   const int BacklogSize = 500;

   ///<summary>Times a backlog of <see cref="BacklogSize"/> tevents, published in one unit of work, from its commit through to the<br/>
   /// handling of the last, after a warmup of a backlog of 10, against the limit <paramref name="minTeventsPerSecond"/>. Each attempt publishes<br/>
   /// a backlog of its own before its clock starts. The Receiver registers unordered handlers<br/>
   /// to minimize the effect of handling order on throughput.</summary>
   async Task RunBacklogAsync(int minTeventsPerSecond)
   {
      var pair = new SenderAndReceiver(HandlingOrder.Unordered);
      _sendersAndReceivers.Add(pair);
      await pair.StartAsync();

      //ncrunch: no coverage end

      await pair.PublishBacklogInSingleUnitOfWork(10); //Warmup

      Task? handling = null;
      var summary = await TimeAsserter.ExecuteAsync(() => handling!,
                                                    setup: () => handling = pair.PublishBacklogInSingleUnitOfWork(BacklogSize),
                                                    maxTotal: TimeSpan.FromSeconds((double)BacklogSize / minTeventsPerSecond),
                                                    description: $"the handling of a backlog of {BacklogSize} exactly-once tevents published in one unit of work, from its commit");
      TestContext.Current.TestOutputHelper!.WriteLine($"Exactly-once tevents of a backlog handled a second: {BacklogSize / summary.Total.TotalSeconds:F0}, {BacklogSize} in {summary.Total.TotalMilliseconds:F0} ms, the limit {minTeventsPerSecond} a second");

      //ncrunch: no coverage start
   }

   ///<summary>How many keys the tevents of a round of order per key are about, each published by one of ten units of work at once.</summary>
   const int OrderingKeyCount = 100;

   ///<summary>How long the Receiver's handler waits in a round of order per key, as a handler that waits for something outside its<br/>
   /// process does.</summary>
   static readonly TimeSpan KeyedHandlerDelay = TimeSpan.FromMilliseconds(20);

   KeyedSenderAndReceiver? _keyedSenderAndReceiver;

   ///<summary>Times the tevents that the limit, <paramref name="minTeventsPerSecond"/>, allows <see cref="TargetDurationSeconds"/> for, and at<br/>
   /// least two of each key, over <see cref="OrderingKeyCount"/> keys, to a Receiver that partitions its handling order by<br/>
   /// key and whose handler waits <see cref="KeyedHandlerDelay"/>, after a warmup of one tevent of each key. Each<br/>
   /// key's tevents must reach the handler in the order they were published.</summary>
   async Task RunInOrderPerKeyAsync(int minTeventsPerSecond)
   {
      var tevents = (int)Math.Ceiling(Math.Max(2 * OrderingKeyCount, minTeventsPerSecond * TargetDurationSeconds) / OrderingKeyCount) * OrderingKeyCount;
      var pair = _keyedSenderAndReceiver = new KeyedSenderAndReceiver();
      await pair.StartAsync();

      //ncrunch: no coverage end

      await pair.PublishAndAwaitHandlingAsync(OrderingKeyCount, OrderingKeyCount, KeyedHandlerDelay); //Warmup

      var summary = await TimeAsserter.ExecuteAsync(() => pair.PublishAndAwaitHandlingAsync(tevents, OrderingKeyCount, KeyedHandlerDelay),
                                                    maxTotal: TimeSpan.FromSeconds((double)tevents / minTeventsPerSecond),
                                                    description: $"{tevents} exactly-once tevents of {OrderingKeyCount} keys, ten units of work at once, through to a handler that takes {KeyedHandlerDelay.TotalMilliseconds} ms, in order per key");
      TestContext.Current.TestOutputHelper!.WriteLine($"Exactly-once tevents handled a second in order per key: {tevents / summary.Total.TotalSeconds:F0}, {tevents} in {summary.Total.TotalMilliseconds:F0} ms, the limit {minTeventsPerSecond} a second");
      pair.OutOfOrderTeventCount.Must().Be(0);

      //ncrunch: no coverage start
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var senderAndReceiver in _sendersAndReceivers) await senderAndReceiver.DisposeAsync();
      if(_keyedSenderAndReceiver != null) await _keyedSenderAndReceiver.DisposeAsync();
   }
}
