# Deleting handled tessages at once, or keeping them for a cleanup job

Measured 2026-12-20 for the topic
[Measuring: delete handled tessages at once, or keep them for a cleanup job](cloyt:topic?id=d7ece0419d194b98b7900496cd760cec).

The question: today the inbox marks a handled tessage's row succeeded and keeps it forever. Should it delete the row in
the unit of work that handles the tessage, or keep rows for a retention window and have a cleanup job delete them in
batches, at a quiet time?

Only the inbox was measured. The outbox would change the same way, and is not measured here.

## How

- **Where:** threadripper, an AMD Ryzen Threadripper 1950X with 32 logical processors and 64 GB, held exclusively by
  [@machine-manager](aigent:e0ec3d64501c4eb2a4098707b6a66b6a) from 07:54 to 09:12 CET. Five orphaned Dropbox crash handlers used about 5 of the 32 logical processors throughout.
- **Databases:** threadripper's own PostgreSQL, MySQL 9.7 and SQL Server, through its DbPool service. Every commit
  waited for the disk, as production's do: MySQL on its durable server, port 3306.
- **Code:** measurement scaffolding on the branch `clean-out-old-tessages`, commits `91f262b062` to `c54bb94042`.
  One build measures both models: `COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE` switches the inbox's `MarkAsSucceededAsync`
  from its `UPDATE … SET Status = Succeeded` to a `DELETE` of the same row. The scaffolding is to be reverted.
- **Facts:** `ExactlyOnceThroughputPerformanceTests`, each timed run 20 times longer than usual (3 to 12 s). The
  measurement class `InboxRetentionMeasurements` covered the rest. Debug build, Microsoft DI, named pipes.
- The tevents' bodies were 70 characters, a `ThroughputTevent`'s. Larger bodies make the tables larger, not the indexes.
- **The runs' output** is in [the folder beside this document](deleting-handled-tessages-at-once-or-keeping-them/), with
  `log.txt` saying when each ran.

## 1. Throughput at peak: no cost on any engine

Tessages handled a second, median of 3 runs that alternated between the models. MySQL's are its 3 runs on its own (see
below).

| Scenario | PostgreSQL keeps | deletes | MySQL keeps | deletes | SQL Server keeps | deletes |
|---|---:|---:|---:|---:|---:|---:|
| One after another, tevents | 633 | 638 | 97 | 97 | 386 | 349 |
| One after another, tommands | 661 | 675 | 107 | 108 | 511 | 530 |
| Ten at once, tevents | 837 | 824 | 124 | 123 | 575 | 590 |
| Ten at once, `HandlingOrder.None` | 2,076 | 2,243 | 231 | 236 | 2,383 | 2,363 |
| Four pairs at once, in all | 1,376 | 1,383 | 192 | 191 | 1,112 | 1,118 |
| A backlog in one unit of work | 4,050 | 4,497 | 1,357 | 1,335 | 3,099 | 3,097 |
| Ten at once, in order per key, 20 ms handler | 632 | 633 | 241 | 242 | 630 | 630 |

- **PostgreSQL:** equal, or 8 to 11% faster deleting at once: the backlog and `HandlingOrder.None`.
- **MySQL:** equal within 2%.
- **SQL Server:** equal within 4%, except one tevent after another: 10% slower deleting at once (341, 377 and 349
  against 386, 400 and 372).
- MySQL's rates varied by up to a factor of 2 when its runs alternated with the other engines' (rounds 1 to 3, in the
  run files), in both models alike. Its three runs on its own varied by less than 10%.

## 2. What the server does for each handled tessage

Counters over 4,000 tevents (2,000 on MySQL), ten units of work at once, and over a backlog of as many. PostgreSQL's and
MySQL's counters are the server's, the Sender's database included, whose work is the same in both models. SQL Server's
are the Receiver's database's.

| For each tessage | keeps, ten at once | deletes, ten at once | keeps, backlog | deletes, backlog |
|---|---:|---:|---:|---:|
| PostgreSQL WAL bytes | 2,484 | 1,825 | 2,673 | 2,024 |
| PostgreSQL WAL records | 26.8 | 21.8 | 28.7 | 23.3 |
| MySQL redo log bytes | 4,262 | 4,412 | 3,140 | 3,366 |
| MySQL buffer pool write requests | 53 | 61 | 37 | 46 |
| SQL Server log bytes, the Receiver's | 5,019 | 5,023 | 4,363 | 4,397 |

- **PostgreSQL** writes a quarter less WAL deleting at once. The update changes an indexed column, `Status`, so it
  writes a new copy of the row and a new entry in each of its four indexes; a delete marks the row dead.
- **MySQL** writes 4 to 7% more redo and 15 to 26% more pages deleting at once. A delete marks the row and its entries
  in all four indexes, where the update changes the row in place and moves one index entry.
- **SQL Server** writes the same log either way.
- **No lock waits and no deadlocks** on any engine, in either model.

## 3. A retention window: a million handled tessages kept

The Receiver's inbox held a million rows marked succeeded, as a retention window would. That was 343 MB on PostgreSQL,
361 MB on MySQL and 372 MB on SQL Server. Medians of 3 runs, alternating with a Receiver whose inbox was empty, in the
same process:

| Tessages a second | empty | a million kept |
|---|---:|---:|
| SQL Server, one after another | 518 | 503 |
| SQL Server, ten at once | 600 | 588 |
| MySQL, one after another | 54 | 56 |
| MySQL, ten at once | 80 | 80 |
| PostgreSQL, one after another | 469 | 629 |
| PostgreSQL, ten at once | 283 | 625 |

Keeping a million rows slowed handling by at most 3%. PostgreSQL's empty Receiver varied from 248 to 596, so its row
says nothing either way.

## 4. The cleanup job

Batches of 1,000 rows, oldest first, each batch a transaction of its own, one after another.

| | PostgreSQL | MySQL | SQL Server |
|---|---:|---:|---:|
| Time to delete the million | 12.7 s | 80.6 s | 79.2 s |
| Rows a second | 78,855 | 12,404 | 12,630 |
| A batch, median | 12.8 ms | 57.4 ms | 69.3 ms |
| A batch, 95th percentile | 16.4 ms | 197.5 ms | 174.0 ms |

**Running during load,** the job cut the Receiver's throughput:

| Tessages a second | before the job | while it ran | change |
|---|---:|---:|---:|
| PostgreSQL, one after another | 629 | 442 | −30% |
| PostgreSQL, ten at once | 625 | 538 | −14% |
| MySQL, one after another | 56 | 37 | −34% |
| MySQL, ten at once | 80 | 48 | −40% |
| SQL Server, one after another | 503 | 459 | −9% |
| SQL Server, ten at once | 588 | 568 | −3% |

**After the job,** 75 s later:

- **SQL Server:** the index on `TessageId`, random GUIDs, kept 8,342 pages, 65 MB, 1% full and 89% fragmented, for the
  16,020 rows left. One tessage after another then ran 15% slower than on the empty Receiver: 480 against 563 a second.
  Ten at once was unaffected. The other three indexes shrank to their rows. A rebuild of the index would likely restore
  it, but that wasn't measured.
- **PostgreSQL:** 1,016,020 dead rows awaited autovacuum, which hadn't run yet, in the unchanged 350 MB. Handling ran
  at full speed: 698 against 697.
- **MySQL:** the file kept 360 MB free, which InnoDB reuses and never gives back. Handling ran at full speed: 103 against
  103.

**The batch statement needs an index in its order.** Its first version selected the rows by `Status` and ordered them
by `GeneratedId`. On MySQL it sorted every remaining retained row for each batch, 3 to 5 s a batch, an hour for the
million: stopped at 836,000 rows left. Ordered by the stream position's index, which stands in for an index a real job
would have on when each row was handled, a batch took 57 ms.

## 5. Storage after 10,000 handled tessages

On a table emptied first. 3,000 tessages on MySQL, whose Receiver falls minutes behind its Sender at 130 a second.

| 75 s after the last | keeps | deletes |
|---|---|---|
| PostgreSQL | 3.9 MB: 10,000 rows, 10,020 dead | 3.1 MB: no live rows, 10,020 dead, awaiting autovacuum |
| MySQL | 97 pages in the table, 35 in its indexes | 1 page in each |
| SQL Server | 4 MB: 515 pages; the `TessageId` index 99% fragmented, 66% full | 1 page in each index |

PostgreSQL leaves one dead row for each handled tessage in either model: the update's old row, or the deleted row.

## Incidents in the runs

- The first storage runs measured tables that a pooled database had grown in an earlier fact, and MySQL's Receiver fell
  more than 30 s behind its Sender. They were run again on emptied tables, with ten minutes to catch up. Section 5 has
  the second runs.
- Deskmancer copied files to threadripper until 6 s into the first run, during its start-up, before any timed run.
