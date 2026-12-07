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

Its listener enables SqlClient's EventSource as `Compze.Sql.InternalSpecifications` loads, and never disables
it. SqlClient 6.1.3 reads whether the EventSource is enabled twice as it writes a request's headers, to size
them and to write its trace header, so enabling or disabling it while another thread writes a command garbles
that command. A listener created and disposed around each cancelled command did that to the specifications
beside it until 2026-12-07.

### Cancelling SQL Server commands during SqlClient startup

Two publications to one receiver advance the same counter. SQL Server holds its exclusive lock until the
first publication's transaction ends. The second publication must be able to cancel while that transaction
is still open.

SqlClient 6.1.3 registers its token in `InternalExecuteReaderAsync`, then calls `BeginExecuteReaderInternal`,
which clears `_pendingCancel`. Cancellation between the two disappears. SQL Server showed the second publication
still waiting on the counter's `UPDATE` with `LCK_M_X` on both SQL Server combinations. Calling `SqlCommand.Cancel`
immediately after the async call returns can also be too early. In a separate held-row experiment, the driver
traced sending attention and the update still waited until SQL Server's lock timeout.

For a cancellable SQL text batch, `SqlCommandCE.UseCancellableReaderAsync` starts the batch with
`SELECT 0; RAISERROR(N'', 0, 1) WITH NOWAIT;`. The severity-zero message flushes the first result before
the original statements can block. After SqlClient receives it, registering `SqlCommand.Cancel` also
acts on a token cancelled during startup. The registration covers advancing to the original result, reading
it and closing the reader. The original command, parameters and transaction perform all the work.
The non-query reads through the final result for the affected-row count and output parameters.
The helper restores the command text before returning it to its owner.

This costs an extra response on each cancellable execution. A token that cannot be cancelled uses the
native command. The first read deliberately uses `CancellationToken.None`. Giving SqlClient the token during
startup too timed out again in the blocked-publication specification. Its [Cancel implementation](https://github.com/dotnet/SqlClient/blob/v6.1.3/src/Microsoft.Data.SqlClient/netcore/src/Microsoft/Data/SqlClient/SqlCommand.cs#L963-L978)
skips a second cancel while one is pending, so a replay cannot be relied on after an early attention.
Cancellation after the command starts takes effect only after the first result arrives. A wait before
then, such as compilation behind a schema modification, can last until the command timeout. The prefix also changes the batch's initial `@@ROWCOUNT` and sends a severity-zero information
message. The covered commands do not depend on either. Schema scripts and statements required to come
first in their batch cannot use this prefix.

`CancelBeforeSqlClientClearsPendingCancellation` interrupts the public publication in the .NET task trace's
`TraceOperationBegin` for `TaskFactory.FromAsync: <InternalExecuteReaderAsync>`. SqlClient's own
`BeginExecute` event comes after the reset. A runtime or driver change to this trace may require moving the
specification's cancellation point. To retire the workaround, verify both cancellation during reader startup
and cancellation of an already blocked update with the candidate driver. The held-row experiment still
reached the server lock timeout with SqlClient 8.0.0 on 2026-12-07.
