# Hacks and fragile ways in Compze

Where Compze's code depends on something that may change without notice, such as an operating system's interface that
its documentation reserves for itself. Each entry's code carries a `hack:` comment naming it, so that one search finds
every place: `grep -rn "hack:" src Directory.Build.targets`.

### `windows-process-ids-using-a-file`: the processes using one file

- **Does:** `NtQueryInformationFile` with `FileProcessIdsUsingFileInformation` (47), which Microsoft's documentation calls
  "reserved for system use", through a handle opened only to read the file's attributes.
  `src/Compze.Internals.SystemCE/IOCE/IdsOfTheProcessesUsingAFile.cs`.
- **Depends on:** the information class's number and its layout: a count, then the process ids, each as long as a
  pointer.
- **Fails:** if Windows changes it, `IdsOfTheProcessesUsingAFile.Of` throws an `IOException` naming the NTSTATUS, and
  `FileReplacement`'s failures say that Windows didn't tell who uses the file, instead of naming the processes.
- **Could replace it:** Windows' Restart Manager, which is documented, at about 700 ms a file instead of about 80 ms,
  and which refuses a folder (measured 2026-11-24).
- **Also used by:** the tooling in `~/.claude`, whose entry of the same name is in its `dev_docs/hacks-and-fragile-ways.md`.

### `msbuild-compile-inputs-hash`: compiling again when the compiler's features change

- **Does:** adds `$(Features)` to the item `CoreCompileCache` before the SDK's target `_GenerateCompileDependencyCache`
  hashes it into `obj/<project>.CoreCompileInputs.cache`, which decides whether an incremental build compiles again.
  `Directory.Build.targets`, target `CompzeCompileAgainWhenTheCompilerFeaturesChange`.
- **Depends on:** the names of that target and that item, both private to the SDK (`Microsoft.Common.CurrentVersion.targets`).
- **Fails:** loudly. `CompzeStopWhenTheCompilerFeaturesAreOutsideTheHash` stops the build before `CoreCompile` when
  `CoreCompileCache` lacks the features or holds none of the compiled files. Without it, a rename would leave each assembly compiled as
  it was after a build with `/p:CompzeRuntimeAsync=false`, or the reverse, silently.
- **Could replace it:** nothing documented, as of the .NET 11 SDK: the SDK hashes the defines and the language version,
  not the features.

### `sqlite-shared-memory-file-of-an-exited-process`: opening a WAL database a killed process mapped

- **Does:** retries a SQLite connection's configuration, its first use of the database, for up to 30 seconds while it fails
  with `SQLITE_IOERR_TRUNCATE`. `src/Compze.Sql.Sqlite/_private/SharedMemoryFileOfAnExitedProcess.cs`.
- **Why:** the first process to open a WAL database empties its shared-memory file, `{database}-shm`, and Windows refuses to
  shorten a mapped file. A killed process's mapping can outlive the process for a moment, so its replacement failed to start
  with SQLite's `disk I/O error`: 38 times in 783 runs of the scheduled-publication specification on Windows CI under load.
- **Depends on:** SQLite before 3.54.0 reporting that refusal as `SQLITE_IOERR_TRUNCATE` on the connection's first statement,
  which on Windows logs no operating-system error; and the mapping going away on its own.
- **Fails:** when the mapping outlasts the 30 seconds, the open fails with `disk I/O error`, as without the retry.
- **Could replace it:** SQLite 3.54.0 or later, which writes zeros over the file instead (check-in 5ee733befe, 2026-10-05).
  Compze bundles 3.53.3 through Microsoft.Data.Sqlite 9.0.23, and on 2026-12-05 no SQLitePCLRaw native package on
  nuget.org had 3.54.

### Recognising SqlClient cancellation before a command is sent

SqlClient 6.1.3's `SQL.OperationCancelled()` creates a plain `InvalidOperationException` with no public
error code. It can throw while acquiring the command's TDS session or flushing the first packet.
`SqlExceptions.MsSql.IsCommandCancellation` checks the exception's exact type, its originating assembly
and its message against SqlClient's own `Microsoft.Data.SqlClient.Resources.Strings` resource
`SQL_OperationCancelled`. The neutral resource and SqlClient's loaded satellite assemblies cover the
throwing thread's UI culture even when the caller uses another. The pool also requires the caller's token to be cancelled.

The resource base and key are internal to the driver. If an upgrade changes either, cancellation can reach the
caller as an `InvalidOperationException`. The SQL Server specifications interrupt real commands at reader
start, at the synchronous start of a DbPool reservation command and during the first packet write.
`CancelSqlClientCommandAtBeginExecute` relies on the driver's execution trace raising `BeginExecute` on
the calling thread after cancellation is registered and before it acquires a TDS session. Moving the event
can change which cancellation path the reader and reservation specifications exercise.
