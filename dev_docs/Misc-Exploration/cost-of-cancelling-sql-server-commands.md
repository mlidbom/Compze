# What the SQL Server cancellation workaround costs

**Decision, 2026-12-07.** Magnus retained the extracted scalar helper for the outbox delivery stream counter alone.
Wider use increased allocations in all three measured commands and reduced measured throughput. We had observed no lost cancellation at the
other sites. When a cancellation is lost on a blocked command, it can wait until the lock is released or
the command times out. The abandoned experiment and its runnable benchmarks are preserved at `811e8ae12`.

On 2026-12-07, applying the outbox counter's cancellation workaround to all 25 cancellable SQL Server command
sites cost 1.70–2.65 KiB of managed allocations per cheap command. Median exactly-once throughput fell from
141.66 to 126.84 publications/s. The five-round throughput ranges overlap.

## One command on an open SQL Server connection

Each operation created and disposed its own command and used a token that could be cancelled. The scalar read
one integer. The insert wrote one row to a session-local temporary table. The reader summed three integer rows.
Connection setup, table creation and binding the benchmark delegates happened outside the measured operation.

| Operation | Native mean ± SD | Widened mean ± SD | Mean difference | Native → widened managed allocation |
|---|---:|---:|---:|---:|
| Scalar | 290.2 ± 11.2 µs | 342.4 ± 24.1 µs | +52.2 µs (+18.0%) | 3.05 → 4.75 KiB |
| Single-row insert | 223.7 ± 5.0 µs | 225.5 ± 7.7 µs | +1.8 µs (+0.8%) | 1.84 → 4.49 KiB |
| Three-row read | 190.1 ± 4.4 µs | 213.4 ± 10.5 µs | +23.3 µs (+12.3%) | 2.60 → 4.91 KiB |

BenchmarkDotNet 0.15.8 used the repository's in-process toolchain, one launch, three warmups and eight requested
measurement iterations. SD is the standard deviation of the iterations BenchmarkDotNet retained. The observed
insert difference is smaller than the variation within either run. These figures describe this SQL Server and these
small batches.

## Exactly-once publication through receipt by a remote handler

The existing Tessaging performance specifications measure best-effort tueries. A new measurement used the existing
exactly-once endpoint fixture on both revisions. Each round warmed the route with one publication and waited for its
remote handler. It then timed 100 sequential independent publications with a cancellable token through invocation of
the hundredth remote handler. Endpoint setup and shutdown were outside the stopwatch. The combination was
`MsSql:Microsoft:NamedPipes`, with `COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY=false`.

| Publications/s | Round 1 | Round 2 | Round 3 | Round 4 | Round 5 | Median |
|---|---:|---:|---:|---:|---:|---:|
| Released counter workaround | 142.61 | 132.83 | 136.94 | 149.66 | 141.66 | 141.66 |
| Widened workaround | 102.80 | 126.84 | 126.88 | 109.15 | 141.13 | 126.84 |

Both Release builds ran on threadripper with its local SQL Server and SqlClient 6.1.3. Production code in the
baseline was main at `5d31c5cbc`, measured with the instruments at `97d688e6e`. The widened implementation
was `811e8ae12`. The baseline ran first. Both measurements had threadripper's exclusive turn and competing aigent
workloads were paused. The machine recorder showed comparable CPU use during the timed workloads. With five
rounds in each of two successive runs, the 10.5% median difference is a rough estimate for this workload.

## Which commands changed in the experiment

* The 24 cancellable Tessaging command sites cover the inbox, outbox, delivery stream counter, tommand execution
  state and peer registry. The 25th site is the SQL Server database process-lock keepalive. Together these use
  seven scalar, thirteen non-query and five reader calls. The counter already had the prefix on main.
* Schema scripts stay on the native path because some SQL statements must begin their batch. The type-ID interner,
  document DB, tevent store and memory image state store have no SQL Server command sites that pass a cancellation
  token. Their synchronous commands and the tevent store's tokenless async history read stay on the native path.
* The Tessaging endpoint catalog, tokenless inbox and outbox operations, and process-lock acquisition and release
  also use native execution. Connection opening has its own cancellation mechanism. A routed call whose token
  cannot be cancelled uses native execution without the prefix.

SQL Server still takes the delivery stream counter lock in the publication's transaction and commits the counter
and outbox writes together. The change concerns when the client can interrupt a running batch. A cancellation
during startup waits for the first result or the command timeout, including if compilation waits for a schema
lock. [Cancellation mechanism and driver dependency](../hacks-and-fragile-ways.md#cancelling-sql-server-commands-during-sqlclient-startup)
