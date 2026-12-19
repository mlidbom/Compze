# Hacks and fragile ways in Compze

Where Compze's code depends on something that may change without notice, such as an operating system's interface that
its documentation reserves for itself. Each entry's code carries a `hack:` comment naming it, so that one search finds
every place: `grep -rn "hack:" src Directory.Build.targets`.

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

### `windows-port-tracker-fails-a-random-port`: binding a listener to a random port once more

- **Does:** when a bind to port 0 fails with `SocketError.NoBufferSpaceAvailable` (WSAENOBUFS, 10055), binds a new socket
  once more. `src/Compze.Tessaging/_internal/Transport/Tcp/TcpListeningSocket.cs`, which the TCP transport's listener and
  Compze.Hosting's `EndpointRegistryServer` start listening with. The specifications' stand-ins retry the same way, since
  they can't reach Compze's internals: `test/Compze.Tests.Infrastructure/Net/TcpListenerOnAFreePort.cs`, and the ASP.NET
  Core server of `When_a_compze_container_is_used_as_service_provider_for_AspNetCore`, around Kestrel's bind.
- **Works around:** a defect in Windows' flow steering engine (`fse.sys`) when its port tracker is on
  (`PortTrackerEnabledMode=2`), as it is with Hyper-V. When Windows picks the random port 65535, the number wraps to 0, the
  tracker rejects it, and the bind fails as if the ports had run out. Measured on Magnus's machine, 2026-12-08: 13 failures
  in about 290,000 binds to port 0, about the 1 in 16,384 the wrap predicts, while 15,000 ports were free. The analysis is
  on topic 234f21448098458793ffdcbd0790bdeb, the fix on topic 11e2ab9ec1e248e89d998b015f8566a4.
- **Depends on:** the defect failing one random pick, not the next: the second bind picks another port.
- **Fails:** a real shortage of ports fails the second bind too, and the start fails with that bind's exception, as
  without the workaround. Each retry logs a line at the information level.
- **Could replace it:** nothing on our side; Windows fixing the defect makes the retry never fire.

### `windows-cancelled-name-lookup-is-a-socket-exception`: a connection open cancelled as it looks up the server's name

- **Does:** turns a `SocketException` whose `SocketErrorCode` is WSA_E_CANCELLED (10111), which `SocketError` has no
  member for, into an `OperationCanceledException` for the caller's token, while that token is cancelled.
  `ConnectionSource.OpenAsync`, in Compze.Internals.Sql.Common, through which every asynchronous open of every engine goes.
  The code moved to the fproj Compze.Internals, `mlidbom/Compze.Internals`, on 2026-12-19, and this entry belongs there.
- **Works around:** a race in .NET's name lookup on Windows (`NameResolutionPal.Windows.cs`, .NET 11). When the token is
  cancelled between `GetAddrInfoExW` starting the lookup and .NET registering for the token's cancellation, the
  registration runs the cancellation at once: `GetAddrInfoExCancel` ends the lookup, and its completion runs before the
  registration is stored. The completion then sees no cancelled token, and reports WSA_E_CANCELLED as a `SocketException`
  instead of an `OperationCanceledException`. Npgsql 9.0.4 lets it through as it is. CI caught it on 2026-12-09, run
  48192462491, attempt 1: an endpoint stopping by force stopped on a fatal failure instead, as its outbox's backlog load
  opened a connection.
- **The other drivers:** MySqlConnector 2.6.1 looks the name up the same way, and turns any failure to connect while its
  caller's token is cancelled into an `OperationCanceledException` itself. SqlClient 6.1.3 looks it up in its native
  network library on Windows, and with the synchronous `Dns.GetHostAddresses` in its managed one.
- **Depends on:** .NET reporting the race as a `SocketException` with that code, raw, and the driver letting it through.
- **Fails:** if .NET or a driver reports the race another way, such as wrapped, an endpoint whose stop cancels an open
  stops on a fatal failure again, as before the workaround.
- **Could replace it:** nothing on our side; a .NET whose completion knows the cancelled token in this race makes the
  workaround never fire.
- **Also used by:** DbPool, from 0.31.0-alpha, in every asynchronous connection open, including those of its service.

### Recognising SqlClient cancellation before a command is sent

SqlClient 6.1.3's `SQL.OperationCancelled()` creates a plain `InvalidOperationException` with no public
error code. It can throw while acquiring the command's TDS session or flushing the first packet.
`SqlExceptions.MsSql.IsCommandCancellation` checks the exception's exact type and its message against SqlClient's own
`Microsoft.Data.SqlClient.Resources.Strings` resource `SQL_OperationCancelled`. The neutral resource and SqlClient's
loaded satellite assemblies cover the throwing thread's UI culture even when the caller uses another. Its callers also
require the caller's token to be cancelled: `IMsSqlConnectionPool`, and `MsSqlDatabaseProcessLocks` for a take and for
a held lock's keepalive.

It doesn't check which frame threw the exception. SqlClient's `DbCommand.ExecuteReaderAsync`, which Compze executes
every reader with, rethrows the failure from a continuation, with `throw`, which starts its stack trace again. Once a
process has run that continuation often, the JIT's dynamic PGO inlines it into .NET's
`ContinuationResultTaskFromResultTask'2.InnerInvoke`, whose frame then threw it last. CI run 50483514655 failed on
that on 2026-12-19, while the check still required the throwing frame to be SqlClient's: an endpoint's graceful stop
ended on a fatal failure. A probe of the same continuation on .NET 11 threw from .NET's frame after about 280,000 calls.
So an `InvalidOperationException` of the caller's own, with exactly SqlClient's cancellation message, also counts as a
cancellation while the caller's token is cancelled.

The resource base and key are internal to the driver. If an upgrade changes either, cancellation can reach the
caller as an `InvalidOperationException`. The SQL Server specifications interrupt real commands at reader
start, through `SqlCommand.ExecuteReaderAsync` and through `DbCommand.ExecuteReaderAsync`, at a process lock's take,
at the synchronous start of a DbPool reservation command and during the first packet write. One rethrows SqlClient's
failure from a frame of its own, as the inlined continuation does: no specification can make the JIT inline it.
`CancelSqlClientCommandAtBeginExecute` relies on the driver's execution trace raising `BeginExecute` on
the calling thread after cancellation is registered and before it acquires a TDS session. For a command started
after an await, such as a process lock's take, its `OfTheFirstCommandOn` matches the event's `database` payload
instead of its thread. Moving the event, or dropping that payload, can change which cancellation path the reader,
process lock and reservation specifications exercise.

Its listener enables SqlClient's EventSource as `Compze.Sql.InternalSpecifications` loads, and never disables
it. SqlClient 6.1.3 reads whether the EventSource is enabled twice as it writes a request's headers, to size
them and to write its trace header, so enabling or disabling it while another thread writes a command garbles
that command. A listener created and disposed around each cancelled command did that to the specifications
beside it until 2026-12-07.

**Also used by:** the type-id interner's copy of Compze.Sql, in `Compze.TypeIdentifiers.Sql.MicrosoftSql`'s
`SqlExceptions.MsSql.IsCommandCancellation`, since 0.70.0-alpha, which lives in mlidbom/Compze.TypeIdentifiers since 2026-12-19. An
upgrade of SqlClient that breaks one breaks the other, so check both.

### Cancelling SQL Server commands during SqlClient startup

Two publications to one receiver advance the same counter. SQL Server holds its exclusive lock until the
first publication's transaction ends. The second publication must be able to cancel while that transaction
is still open.

SqlClient 6.1.3 registers its token in `InternalExecuteReaderAsync`, then calls `BeginExecuteReaderInternal`,
which clears `_pendingCancel`. Cancellation between the two disappears. SQL Server showed the second publication
still waiting on the counter's `UPDATE` with `LCK_M_X` on both SQL Server combinations. Calling `SqlCommand.Cancel`
immediately after the async call returns can also be too early. In a separate held-row experiment, the driver
traced sending attention and the update still waited until SQL Server's lock timeout.

Only the outbox delivery stream counter uses `SqlCommandBX.ExecuteCancellableScalarAsync`. For a cancellable
advance, it prefixes the counter batch with `SELECT 0; RAISERROR(N'', 0, 1) WITH NOWAIT;`. The severity-zero
message flushes a result before the counter tries to take the row lock. After receiving it, the helper registers
`SqlCommand.Cancel`. This also interrupts the batch when cancellation was requested during startup. The
registration remains active while the reader advances to the counter's result and reads it. SQL Server
executes the original statements on the same connection in the publication's transaction.

The first read deliberately uses `CancellationToken.None`. Giving SqlClient the token during startup too
reproduced the timeout in the blocked-publication specification. Its [Cancel implementation](https://github.com/dotnet/SqlClient/blob/v6.1.3/src/Microsoft.Data.SqlClient/netcore/src/Microsoft/Data/SqlClient/SqlCommand.cs#L963-L978)
skips a second cancel while one is pending. A wait before the first result, such as compilation behind a
schema modification, can last until the command timeout. A token that cannot be cancelled uses the native
scalar command. [Measurements and decision on wider use](Misc-Exploration/cost-of-cancelling-sql-server-commands.md)

`CancelBeforeSqlClientClearsPendingCancellation` interrupts the public publication in the .NET task trace's
`TraceOperationBegin` for `TaskFactory.FromAsync: <InternalExecuteReaderAsync>`. SqlClient's own
`BeginExecute` event comes after the reset. A runtime or driver change to this trace may require moving the
specification's cancellation point. To retire the workaround, verify both cancellation during reader startup
and cancellation of an already blocked update with the candidate driver. The held-row experiment still
reached the server lock timeout with SqlClient 8.0.0 on 2026-12-07.
