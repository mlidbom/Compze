- **A SQL Server command that a cancellation interrupts before it is sent reaches the caller as an `OperationCanceledException`, whichever
  frame threw SqlClient's failure last.** Once a process had executed many readers, the JIT could inline SqlClient's own continuation into
  .NET's, and the cancellation then reached the caller as SqlClient's `InvalidOperationException`, "Operation cancelled by user.": an
  exactly-once endpoint whose stop cancelled its delivery stream's read of undelivered tessages stopped on a fatal failure. An
  `InvalidOperationException` with exactly SqlClient's cancellation message, thrown while the caller's token is cancelled, now counts as
  a cancellation wherever it was thrown.
- **A database process lock's take, and the keepalive of a held one, recognise the same failure.** A take that its caller's token
  cancelled threw SqlClient's `InvalidOperationException`, and a keepalive that the lock's release interrupted would have reported the lock
  as lost while held.
