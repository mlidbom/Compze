using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Compze.DbPool;
using Compze.Internals.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce.SenderAndReceiver;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>Measurement scaffolding, never to reach main: what keeping handled tessages in the Receiver's inbox costs, and what a<br/>
/// cleanup job that deletes them in batches costs, against deleting each at once. Each fact writes what it measured to the<br/>
/// test's output.</summary>
public class InboxRetentionMeasurements : UniversalTestBase
{
   //wip: The measurements of topic d7ece0419d194b98b7900496cd760cec. Revert this class once they are done.

   ///<summary>Smaller in a trial run of the measurements, which sets <c>COMPZE_MEASUREMENT_TRIAL</c>.</summary>
   static readonly bool Trial = Environment.GetEnvironmentVariable("COMPZE_MEASUREMENT_TRIAL") == "true";

   static readonly int RetainedHandledTessages = Trial ? 20_000 : 1_000_000;
   const int RowsACleanupBatchDeletes = 1_000;
   static readonly int TessagesOfTheStorageMeasurement = Trial ? 500 : 10_000;
   const int RoundsOfTheThroughputComparison = 3;
   static readonly TimeSpan TimeForTheEnginesBackgroundCleanup = TimeSpan.FromSeconds(Trial ? 1 : 75);
   const string SenderOfTheRetainedTessages = "5e7a1ed0-0000-4000-8000-000000000001";

   static readonly bool InboxDeletesAtOnce = Environment.GetEnvironmentVariable("COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE") == "true";

   readonly List<SenderAndReceiver> _pairs = [];

   static int TimedTessages => Trial ? 100 : TestEnv.SqlLayer.ValueFor(msSql: 2_000, mySql: 400, pgSql: 2_000);

   [PCT] public async Task Keeping_a_million_handled_tessages_then_deleting_them_in_batches()
   {
      if(InboxDeletesAtOnce)
      {
         Write("Skipped: it measures keeping handled tessages, and this run deletes them at once.");
         return;
      }

      Write($"Commit durability: {PerformanceTestDatabases.CommitDurability}. Timed tessages a run: {TimedTessages}.");
      var empty = await StartAPairAsync();
      var retaining = await StartAPairAsync();

      var bodyLength = await empty.AverageBodyLengthAsync();
      var prefill = Stopwatch.StartNew();
      await retaining.PrefillAsync(bodyLength);
      Write($"Prefilled the retaining Receiver's inbox with {RetainedHandledTessages:N0} handled tessages, bodies of {bodyLength} characters, in {prefill.Elapsed.TotalSeconds:F1} s.");
      await retaining.WriteStorageAsync("retaining Receiver after the prefill");
      await empty.WriteStorageAsync("empty Receiver");

      await CompareThroughputAsync("Before the cleanup", empty, retaining);

      var job = new CleanupJob(retaining);
      var jobRunning = job.RunAsync();
      var duringTheJob = new List<string>();
      foreach(var (scenario, unitsOfWorkAtOnce) in Scenarios)
         duringTheJob.Add($"{scenario}: {await retaining.RateAsync(unitsOfWorkAtOnce):F0} a second");
      var deletedDuringLoad = job.RowsDeleted;
      var timeDuringLoad = job.Elapsed;
      Write($"While the cleanup job ran, the retaining pair handled: {string.Join("; ", duringTheJob)}. The job deleted {deletedDuringLoad:N0} rows in {timeDuringLoad.TotalSeconds:F1} s meanwhile, {deletedDuringLoad / timeDuringLoad.TotalSeconds:F0} a second.");

      await jobRunning;
      Write($"The cleanup job deleted all {job.RowsDeleted:N0} retained rows in {job.Elapsed.TotalSeconds:F1} s, {job.RowsDeleted / job.Elapsed.TotalSeconds:F0} a second, in batches of {RowsACleanupBatchDeletes:N0}, each in a transaction of its own. A batch took {job.BatchTimes()}.");
      await retaining.WriteStorageAsync("retaining Receiver right after the cleanup");
      await Task.Delay(TimeForTheEnginesBackgroundCleanup);
      await retaining.WriteStorageAsync($"retaining Receiver {TimeForTheEnginesBackgroundCleanup.TotalSeconds:F0} s after the cleanup");

      await CompareThroughputAsync("After the cleanup", empty, retaining);
   }

   [PCT] public async Task Storage_after_ten_thousand_handled_tessages()
   {
      Write($"Commit durability: {PerformanceTestDatabases.CommitDurability}. The inbox {(InboxDeletesAtOnce ? "deletes each handled tessage at once" : "marks each handled tessage succeeded")}.");
      var measured = await StartAPairAsync();
      await measured.TruncateAsync();
      await measured.WriteStorageAsync("emptied, before the tevents");
      var tessages = Trial ? TessagesOfTheStorageMeasurement : TestEnv.SqlLayer.ValueFor(msSql: TessagesOfTheStorageMeasurement, mySql: 3_000, pgSql: TessagesOfTheStorageMeasurement);
      var stopwatch = Stopwatch.StartNew();
      await measured.Pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages, unitsOfWorkAtOnce: 10);
      Write($"{tessages:N0} tevents, ten units of work at once: {tessages / stopwatch.Elapsed.TotalSeconds:F0} a second.");
      await measured.WriteStorageAsync("right after");
      await Task.Delay(TimeForTheEnginesBackgroundCleanup);
      await measured.WriteStorageAsync($"{TimeForTheEnginesBackgroundCleanup.TotalSeconds:F0} s after");
   }

   ///<summary>What the database server does for each handled tessage: the log it writes, the rows it changes, the lock waits.<br/>
   /// PostgreSQL's and MySQL's counters are the server's, so they include the Sender's database, whose work is the same in both<br/>
   /// models; SQL Server's are the Receiver's database's own.</summary>
   [PCT] public async Task Server_work_per_handled_tessage()
   {
      Write($"Commit durability: {PerformanceTestDatabases.CommitDurability}. The inbox {(InboxDeletesAtOnce ? "deletes each handled tessage at once" : "marks each handled tessage succeeded")}.");
      var tessages = Trial ? 200 : TestEnv.SqlLayer.ValueFor(msSql: 4_000, mySql: 2_000, pgSql: 4_000);

      var tenAtOnce = await StartAPairAsync();
      await tenAtOnce.WriteServerWorkAsync($"{tessages:N0} tevents, ten units of work at once", tessages,
                                           () => tenAtOnce.Pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, tessages, unitsOfWorkAtOnce: 10));

      var backlog = await StartAPairAsync(HandlingOrder.None);
      await backlog.WriteServerWorkAsync($"a backlog of {tessages:N0} tevents in one unit of work, to handlers with HandlingOrder.None", tessages,
                                         () => backlog.Pair.PublishABacklogInOneUnitOfWork(tessages));
   }

   static readonly (string Scenario, int UnitsOfWorkAtOnce)[] Scenarios = [("One after another", 1), ("Ten at once", 10)];

   static async Task CompareThroughputAsync(string when, MeasuredPair empty, MeasuredPair retaining)
   {
      foreach(var (scenario, unitsOfWorkAtOnce) in Scenarios)
      {
         var emptyRates = new List<double>();
         var retainingRates = new List<double>();
         for(var round = 0; round < RoundsOfTheThroughputComparison; round++)
         {
            emptyRates.Add(await empty.RateAsync(unitsOfWorkAtOnce));
            retainingRates.Add(await retaining.RateAsync(unitsOfWorkAtOnce));
         }

         Write($"{when}, {scenario}, tevents a second: empty inbox {Rates(emptyRates)}; retaining inbox {Rates(retainingRates)}.");
      }

      static string Rates(List<double> rates) => $"median {rates.Order().ElementAt(rates.Count / 2):F0} ({string.Join(", ", rates.Select(it => it.ToString("F0", CultureInfo.InvariantCulture)))})";
   }

   async Task<MeasuredPair> StartAPairAsync(HandlingOrder receiversHandlingOrder = HandlingOrder.AsAdmitted)
   {
      var pair = new SenderAndReceiver(receiversHandlingOrder);
      _pairs.Add(pair);
      await pair.StartAsync();
      await pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, 20, unitsOfWorkAtOnce: 10); //Warmup
      return await MeasuredPair.OfAsync(pair);
   }

   ///<summary>A Sender and Receiver, and the Receiver's inbox table, in its database.</summary>
   sealed class MeasuredPair
   {
      internal SenderAndReceiver Pair { get; }
      internal IReservedDatabase Database { get; }
      internal string Table { get; }

      MeasuredPair(SenderAndReceiver pair, IReservedDatabase database, string table)
      {
         Pair = pair;
         Database = database;
         Table = table;
      }

      ///<summary>Finds the Receiver's inbox table: the one table of its database whose name ends in <c>_InboxTessages</c>.</summary>
      internal static async Task<MeasuredPair> OfAsync(SenderAndReceiver pair)
      {
         var database = pair.ReceiversDatabase;
         await using var session = await database.OpenASessionOfItsOwnAsync();
         var tables = await QueryAsync(session, TestEnv.SqlLayer.ValueFor(
                                          msSql: "SELECT name FROM sys.tables WHERE name LIKE '%[_]InboxTessages'",
                                          mySql: "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) LIKE '%\\_inboxtessages'",
                                          pgSql: "SELECT table_name FROM information_schema.tables WHERE table_schema = current_schema() AND table_name LIKE '%\\_inboxtessages'"));
         return new MeasuredPair(pair, database, (string)tables.Single()[0]!);
      }

      internal async Task<double> RateAsync(int unitsOfWorkAtOnce)
      {
         var stopwatch = Stopwatch.StartNew();
         await Pair.TransmitAndAwaitTheirHandlingAsync(TessageKind.Tevent, TimedTessages, unitsOfWorkAtOnce);
         return TimedTessages / stopwatch.Elapsed.TotalSeconds;
      }

      ///<summary>Empties the inbox table, its storage too, so that what is measured after starts from nothing: a pooled database<br/>
      /// keeps the storage of the tables an earlier test grew.</summary>
      internal async Task TruncateAsync()
      {
         await using var session = await Database.OpenASessionOfItsOwnAsync();
         await ExecuteAsync(session, $"TRUNCATE TABLE {Table}");
      }

      internal async Task<int> AverageBodyLengthAsync()
      {
         await using var session = await Database.OpenASessionOfItsOwnAsync();
         var rows = await QueryAsync(session, TestEnv.SqlLayer.ValueFor(msSql: $"SELECT AVG(LEN(Body)) FROM {Table}",
                                                                        mySql: $"SELECT AVG(CHAR_LENGTH(Body)) FROM {Table}",
                                                                        pgSql: $"SELECT AVG(length(Body)) FROM {Table}"));
         return (int)Math.Round(Convert.ToDouble(rows.Single()[0], CultureInfo.InvariantCulture));
      }

      ///<summary>Fills the Receiver's inbox with <see cref="RetainedHandledTessages"/> rows marked succeeded, as handled tessages kept for a<br/>
      /// retention window leave it, from a sender of their own, with tessage ids as random as <see cref="Guid.NewGuid"/>'s. Then has the<br/>
      /// engine gather the table's statistics, as it would have for a table that grew over time.</summary>
      internal async Task PrefillAsync(int bodyLength)
      {
         await using var session = await Database.OpenASessionOfItsOwnAsync();
         await ExecuteAsync(session, TestEnv.SqlLayer.ValueFor(
                               msSql: $"""
                                       INSERT INTO {Table} (TypeId, TessageId, SenderEndpointId, DeliveryStreamSequenceNumber, Status, Body)
                                       SELECT TOP ({RetainedHandledTessages}) 1, NEWID(), '{SenderOfTheRetainedTessages}', ROW_NUMBER() OVER (ORDER BY (SELECT NULL)), 1, REPLICATE(N'x', {bodyLength})
                                       FROM sys.all_objects a CROSS JOIN sys.all_objects b CROSS JOIN sys.all_objects c
                                       """,
                               mySql: $"""
                                       INSERT INTO {Table} (TypeId, TessageId, SenderEndpointId, DeliveryStreamSequenceNumber, Status, Body)
                                       SELECT 1,
                                              CONCAT(SUBSTR(h, 1, 8), '-', SUBSTR(h, 9, 4), '-', SUBSTR(h, 13, 4), '-', SUBSTR(h, 17, 4), '-', SUBSTR(h, 21, 12)),
                                              '{SenderOfTheRetainedTessages}', n, 1, REPEAT('x', {bodyLength})
                                       FROM (SELECT n, LOWER(HEX(RANDOM_BYTES(16))) AS h
                                             FROM (SELECT a.d + 10 * b.d + 100 * c.d + 1000 * d.d + 10000 * e.d + 100000 * f.d + 1 AS n
                                                   FROM {Digits} a CROSS JOIN {Digits} b CROSS JOIN {Digits} c CROSS JOIN {Digits} d CROSS JOIN {Digits} e CROSS JOIN {Digits} f) numbers
                                             WHERE n <= {RetainedHandledTessages}) hashed
                                       ORDER BY n
                                       """,
                               pgSql: $"""
                                       INSERT INTO {Table} (TypeId, TessageId, SenderEndpointId, DeliveryStreamSequenceNumber, Status, Body)
                                       SELECT 1, gen_random_uuid(), '{SenderOfTheRetainedTessages}'::uuid, n, 1, repeat('x', {bodyLength})
                                       FROM generate_series(1, {RetainedHandledTessages}) AS n
                                       """));
         await ExecuteAsync(session, TestEnv.SqlLayer.ValueFor(msSql: $"UPDATE STATISTICS {Table}",
                                                               mySql: $"ANALYZE TABLE {Table}",
                                                               pgSql: $"VACUUM ANALYZE {Table}"));
      }

      const string Digits = "(SELECT 0 AS d UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9)";

      ///<summary>Deletes one batch of the oldest retained rows, as a cleanup job's statement would, through an index in the order it<br/>
      /// deletes them: the stream position's index, which here stands in for the index a job would have on when each row was handled.<br/>
      /// Selecting them by status and ordering by the generated id sorted every retained row for each batch on MySQL: 3 to 5 s a batch.</summary>
      internal string CleanupBatchSql => TestEnv.SqlLayer.ValueFor(
         msSql: $"""
                 WITH oldest AS (SELECT TOP ({RowsACleanupBatchDeletes}) * FROM {Table}
                                 WHERE SenderEndpointId = '{SenderOfTheRetainedTessages}' ORDER BY DeliveryStreamSequenceNumber)
                 DELETE FROM oldest
                 """,
         mySql: $"DELETE FROM {Table} WHERE SenderEndpointId = '{SenderOfTheRetainedTessages}' ORDER BY DeliveryStreamSequenceNumber LIMIT {RowsACleanupBatchDeletes}",
         pgSql: $"""
                 DELETE FROM {Table} WHERE GeneratedId IN (SELECT GeneratedId FROM {Table}
                                                           WHERE SenderEndpointId = '{SenderOfTheRetainedTessages}'::uuid
                                                           ORDER BY DeliveryStreamSequenceNumber LIMIT {RowsACleanupBatchDeletes})
                 """);

      ///<summary>Runs <paramref name="workload"/>, and writes how much each of the server's counters grew over it, for each of its<br/>
      /// <paramref name="tessages"/>. Waits before each read for PostgreSQL's sessions to report their counts.</summary>
      internal async Task WriteServerWorkAsync(string workloadDescription, int tessages, Func<Task> workload)
      {
         var before = await ServerCountersAsync();
         var stopwatch = Stopwatch.StartNew();
         await workload();
         var seconds = stopwatch.Elapsed.TotalSeconds;
         var after = await ServerCountersAsync();
         var report = new StringBuilder($"Server work for {workloadDescription}: {tessages / seconds:F0} a second. Each counter's growth, in all, and for each tessage:");
         foreach(var (name, value) in after)
         {
            var growth = value - before.GetValueOrDefault(name);
            report.AppendLine().Append(CultureInfo.InvariantCulture, $"  {name}: {growth:F0}, {growth / tessages:F2} a tessage");
         }

         Write(report.ToString());
      }

      async Task<Dictionary<string, decimal>> ServerCountersAsync()
      {
         if(TestEnv.SqlLayer == SqlLayer.PgSql) await Task.Delay(TimeSpan.FromSeconds(12));
         await using var session = await Database.OpenASessionOfItsOwnAsync();
         var counters = new Dictionary<string, decimal>();
         foreach(var sql in CounterQueries())
            foreach(var row in await QueryAsync(session, sql))
               counters[Convert.ToString(row[0], CultureInfo.InvariantCulture)!] = Convert.ToDecimal(row[1], CultureInfo.InvariantCulture);
         return counters;
      }

      string[] CounterQueries() => TestEnv.SqlLayer.ValueFor<string[]>(
         msSql:
         [
            """
            SELECT 'log_bytes_written' AS name, CAST(num_of_bytes_written AS decimal(20, 0)) AS value FROM sys.dm_io_virtual_file_stats(DB_ID(), 2)
            UNION ALL SELECT 'log_writes', CAST(num_of_writes AS decimal(20, 0)) FROM sys.dm_io_virtual_file_stats(DB_ID(), 2)
            UNION ALL SELECT 'data_bytes_written', CAST(num_of_bytes_written AS decimal(20, 0)) FROM sys.dm_io_virtual_file_stats(DB_ID(), 1)
            """,
            $"""
             SELECT 'inbox_' + name, CAST(value AS decimal(20, 0)) FROM
                 (SELECT SUM(leaf_insert_count) AS leaf_inserts, SUM(leaf_update_count) AS leaf_updates, SUM(leaf_delete_count) AS leaf_deletes,
                         SUM(leaf_ghost_count) AS leaf_ghosts, SUM(leaf_allocation_count) AS leaf_page_splits, SUM(row_lock_wait_count) AS row_lock_waits,
                         SUM(row_lock_wait_in_ms) AS row_lock_wait_ms, SUM(page_latch_wait_count) AS page_latch_waits, SUM(page_latch_wait_in_ms) AS page_latch_wait_ms
                  FROM sys.dm_db_index_operational_stats(DB_ID(), OBJECT_ID('{Table}'), NULL, NULL)) totals
             UNPIVOT (value FOR name IN (leaf_inserts, leaf_updates, leaf_deletes, leaf_ghosts, leaf_page_splits, row_lock_waits, row_lock_wait_ms, page_latch_waits, page_latch_wait_ms)) unpivoted
             """
         ],
         mySql:
         [
            """
            SHOW GLOBAL STATUS WHERE Variable_name IN ('Innodb_os_log_written', 'Innodb_os_log_fsyncs', 'Innodb_data_written', 'Innodb_data_fsyncs',
                                                       'Innodb_pages_written', 'Innodb_rows_inserted', 'Innodb_rows_updated', 'Innodb_rows_deleted',
                                                       'Innodb_row_lock_waits', 'Innodb_row_lock_time', 'Innodb_buffer_pool_write_requests', 'Com_commit')
            """,
            "SELECT NAME, COUNT FROM information_schema.INNODB_METRICS WHERE NAME IN ('lock_deadlocks', 'lock_timeouts', 'lock_row_lock_waits')"
         ],
         pgSql:
         [
            """
            SELECT 'wal_records' AS name, wal_records::numeric AS value FROM pg_stat_wal
            UNION ALL SELECT 'wal_full_page_images', wal_fpi::numeric FROM pg_stat_wal
            UNION ALL SELECT 'wal_bytes', wal_bytes FROM pg_stat_wal
            UNION ALL SELECT 'commits', sum(xact_commit)::numeric FROM pg_stat_database
            UNION ALL SELECT 'rows_inserted', sum(tup_inserted)::numeric FROM pg_stat_database
            UNION ALL SELECT 'rows_updated', sum(tup_updated)::numeric FROM pg_stat_database
            UNION ALL SELECT 'rows_deleted', sum(tup_deleted)::numeric FROM pg_stat_database
            UNION ALL SELECT 'deadlocks', sum(deadlocks)::numeric FROM pg_stat_database
            UNION ALL SELECT 'buffers_hit', sum(blks_hit)::numeric FROM pg_stat_database
            """
         ]);

      internal async Task WriteStorageAsync(string when)
      {
         await using var session = await Database.OpenASessionOfItsOwnAsync();
         var report = new StringBuilder($"Storage of the inbox table {Table}, {when}:");
         foreach(var sql in StorageQueries())
         {
            try
            {
               report.AppendLine().Append(Tabulated(await QueryAsync(session, sql, withColumnNames: true)));
            }
            catch(DbException exception) //Measurement output, not handling: a query the server's permissions refuse is reported, and the others still run.
            {
               report.AppendLine().Append("  refused: ").Append(exception.Message);
            }
         }

         Write(report.ToString());
      }

      string[] StorageQueries() => TestEnv.SqlLayer.ValueFor<string[]>(
         msSql:
         [
            $"SELECT COUNT_BIG(*) AS rows_in_table FROM {Table}",
            $"""
             SELECT i.name AS index_name, ps.page_count, ps.page_count * 8 / 1024 AS mb, ps.record_count, ps.ghost_record_count, ps.version_ghost_record_count,
                    CAST(ps.avg_fragmentation_in_percent AS decimal(5, 1)) AS fragmentation_percent, CAST(ps.avg_page_space_used_in_percent AS decimal(5, 1)) AS page_fullness_percent
             FROM sys.dm_db_index_physical_stats(DB_ID(), OBJECT_ID('{Table}'), NULL, NULL, 'DETAILED') ps
             JOIN sys.indexes i ON i.object_id = ps.object_id AND i.index_id = ps.index_id
             WHERE ps.index_level = 0 AND ps.alloc_unit_type_desc = 'IN_ROW_DATA'
             ORDER BY i.index_id
             """
         ],
         mySql:
         [
            $"SELECT COUNT(*) AS rows_in_table FROM {Table}",
            "SET SESSION information_schema_stats_expiry = 0",
            $"ANALYZE TABLE {Table}",
            $"""
             SELECT TABLE_ROWS AS estimated_rows, DATA_LENGTH DIV 1048576 AS data_mb, INDEX_LENGTH DIV 1048576 AS secondary_indexes_mb, DATA_FREE DIV 1048576 AS free_mb
             FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{Table}'
             """,
            $"""
             SELECT index_name, MAX(CASE WHEN stat_name = 'size' THEN stat_value END) AS pages, MAX(CASE WHEN stat_name = 'n_leaf_pages' THEN stat_value END) AS leaf_pages
             FROM mysql.innodb_index_stats WHERE database_name = DATABASE() AND table_name = '{Table}' AND stat_name IN ('size', 'n_leaf_pages')
             GROUP BY index_name
             """,
            "SELECT COUNT AS purge_history_list_length FROM information_schema.INNODB_METRICS WHERE NAME = 'trx_rseg_history_len'"
         ],
         pgSql:
         [
            $"SELECT COUNT(*) AS rows_in_table FROM {Table}",
            $"""
             SELECT pg_relation_size(s.relid) / 1048576.0 AS heap_mb, pg_indexes_size(s.relid) / 1048576.0 AS indexes_mb, pg_total_relation_size(s.relid) / 1048576.0 AS total_mb,
                    s.n_live_tup, s.n_dead_tup, s.autovacuum_count, s.last_autovacuum
             FROM pg_stat_user_tables s WHERE s.relname = '{Table}'
             """,
            $"SELECT indexrelname AS index_name, pg_relation_size(indexrelid) / 1048576.0 AS mb FROM pg_stat_user_indexes WHERE relname = '{Table}' ORDER BY indexrelname"
         ]);
   }

   ///<summary>Deletes the retained rows, oldest first, in batches of <see cref="RowsACleanupBatchDeletes"/>, each in a transaction of its own,<br/>
   /// one after another, until none is left: as a cleanup job that runs through a retention window's expired rows.</summary>
   sealed class CleanupJob(MeasuredPair measured)
   {
      readonly MeasuredPair _measured = measured;
      readonly List<double> _batchMilliseconds = [];
      readonly Stopwatch _stopwatch = new();
      int _rowsDeleted;

      internal int RowsDeleted => Volatile.Read(ref _rowsDeleted);
      internal TimeSpan Elapsed => _stopwatch.Elapsed;

      internal async Task RunAsync()
      {
         await using var session = await _measured.Database.OpenASessionOfItsOwnAsync();
         _stopwatch.Start();
         while(true)
         {
            var batch = Stopwatch.StartNew();
            var deleted = await ExecuteAsync(session, _measured.CleanupBatchSql);
            _batchMilliseconds.Add(batch.Elapsed.TotalMilliseconds);
            Interlocked.Add(ref _rowsDeleted, deleted);
            if(deleted == 0) break;
         }

         _stopwatch.Stop();
      }

      ///<summary>How long the batches took. Read once <see cref="RunAsync"/> has completed.</summary>
      internal string BatchTimes()
      {
         var ordered = _batchMilliseconds.Order().ToList();
         return $"median {Percentile(0.5):F1} ms, 95th percentile {Percentile(0.95):F1} ms, longest {ordered[^1]:F1} ms, over {ordered.Count:N0} batches";

         double Percentile(double fraction) => ordered[(int)Math.Min(ordered.Count - 1, Math.Floor(fraction * ordered.Count))];
      }
   }

   static string Tabulated(List<object?[]> rows) =>
      string.Join(Environment.NewLine, rows.Select(row => "  " + string.Join(" | ", row.Select(it => Convert.ToString(it, CultureInfo.InvariantCulture)))));

   static async Task<int> ExecuteAsync(DbConnection session, string sql)
   {
      await using var command = session.CreateCommand();
      command.CommandText = sql;
      command.CommandTimeout = 900;
      return await command.ExecuteNonQueryAsync();
   }

   ///<summary>The rows <paramref name="sql"/> answers, its columns' names first with <paramref name="withColumnNames"/>.</summary>
   static async Task<List<object?[]>> QueryAsync(DbConnection session, string sql, bool withColumnNames = false)
   {
      await using var command = session.CreateCommand();
      command.CommandText = sql;
      command.CommandTimeout = 900;
      await using var reader = await command.ExecuteReaderAsync();
      var rows = new List<object?[]>();
      do
      {
         if(withColumnNames && reader.FieldCount > 0) rows.Add([..Enumerable.Range(0, reader.FieldCount).Select(reader.GetName)]);
         while(await reader.ReadAsync())
            rows.Add([..Enumerable.Range(0, reader.FieldCount).Select(index => reader.IsDBNull(index) ? null : reader.GetValue(index))]);
      } while(await reader.NextResultAsync());

      return rows;
   }

   static void Write(string line) => TestContext.Current.TestOutputHelper!.WriteLine(line);

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var pair in _pairs) await pair.DisposeAsync();
   }
}
