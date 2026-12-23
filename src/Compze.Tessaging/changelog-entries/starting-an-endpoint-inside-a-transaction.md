- **Starting an endpoint inside a transaction now throws an `InvalidOperationException`,** before anything has started: starting
  an endpoint can't take part in a transaction, since a rollback couldn't undo it. The start went ahead before, or failed
  partway, and an endpoint whose start fails partway can't be started again.
  - An application that starts an endpoint while a transaction is ambient gets the exception with this version: in a unit of
    work, or in a `TransactionScope` of its own. Start the endpoint before the transaction begins, or after it has ended.
  - The rejected start leaves the endpoint as it was, so the same endpoint can then be started outside the transaction.
