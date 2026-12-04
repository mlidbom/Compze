# Tommand attempts

A tommand attempt is one try of a nontransactional handler. Add `ITommandAttempt` to the registered method's
dependencies when the step needs to observe cancellation, record evidence, or check an outside action left
unfinished by a previous process.

- `Id.TommandId` stays the same across tries. Give it to a host that deduplicates requests or retains receipts.
- `Id.Number` starts at one. `PreviousAttemptWithoutOutcome` identifies the previous try when it began and
  left no committed outcome. The action may already have taken effect.
- `CancellationToken` is cancelled when the endpoint stops the try or its time expires. End the work the
  handler owns before returning.
- `RecordAtOnce` and `RecordAtOnceAsync` execute a strictly local tommand in an independent unit of work.
  Its commit completes before the call returns and survives a crash before the handler result commits.

## Deploying and restarting a worker

The worker holds an operating-system lock independent of its database connection. A replacement waits for the
previous invocation to end or for its process to die. A process that hangs in outside work can delay hand-over
until it exits. A detached process or remote job started by the handler can outlive it. Reconcile such work
through the outside host.

Crash recovery is automatic when the worker restarts under the same account with the same machine-local
application-data directory. Keep its `Compze/TommandRunners` directory on a persistent volume when running in a
container. Preserve the directory and its lock files while any worker may use them. Running a restored copy
or a cloned machine while the original still runs is unsupported.

A clean endpoint stop joins its tries and closes its generation in the database, allowing a move to another
machine. If an unclosed generation belongs to another lock domain, startup fails and identifies its previous
owner. Restart with the original account and directory, complete a clean stop, and then move. A permanently
lost machine requires independent confirmation that its outside work has ended before administrative recovery.
