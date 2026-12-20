# Tommand handling attempts

A tommand handling attempt is one run of a nontransactional handler. Add `ITommandHandlingAttempt` to the registered method's
dependencies when the step needs to observe cancellation, record evidence, or check an outside action left
unfinished by a previous process.

- `Id.TommandId` stays the same across attempts. Give it to a host that deduplicates requests or retains receipts.
- `Id.Number` starts at one. `PreviousAttemptWithoutOutcome` identifies the previous attempt when it began and
  left no committed outcome. The action may already have taken effect.
- `CancellationToken` is cancelled when the endpoint stops the attempt or its time expires. End the work the
  handler owns before returning.
- `RecordAtOnce` and `RecordAtOnceAsync` execute a strictly local tommand in an independent unit of work.
  Its commit completes before the call returns and survives a crash before the handler result commits.

## Deploying and restarting a worker

The worker holds an operating-system lock independent of its database connection. A replacement waits for the
previous invocation to end or for its process to die. A process that hangs in outside work can delay hand-over
until it exits. A detached process or remote job started by the handler can outlive it. Reconcile such work
through the outside host.

Crash recovery is automatic when the worker restarts with the same folder of tommand runner locks: by default
`Compze/TommandRunners` in the local application data folder of the account running it, or the folder the endpoint names
with `ExactlyOnceEndpointBuilder.StoreTommandRunnerLocksIn`. Name one, or keep the default on a persistent volume, when
running in a container. Preserve the folder while any worker may use it, and clean nothing out of it. Every process that
may run the endpoint against the same store on the machine must use the same folder. Running a restored copy or a cloned
machine while the original still runs is unsupported.

A clean endpoint stop joins its handling attempts and closes its generation in the database, allowing a move to another
machine. If an unclosed generation belongs to another lock domain, startup fails and identifies its previous
owner. Restart with the original account and directory, complete a clean stop, and then move. A permanently
lost machine requires independent confirmation that its outside work has ended before administrative recovery.
