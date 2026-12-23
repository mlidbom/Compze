- **Starting a host inside a transaction now throws an `InvalidOperationException`,** before any of its endpoints has started:
  starting an endpoint can't take part in a transaction, since a rollback couldn't undo it. An application that starts its
  host while a transaction is ambient gets the exception with this version: in a unit of work, or in a `TransactionScope` of its
  own. Start the host before the transaction begins, or after it has ended. The same host can be started then.
