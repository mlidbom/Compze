- **An exactly-once endpoint now stops both outbox workers when startup fails or is cancelled before sending begins.**
  Previously, disposing the endpoint could report a background `System.ObjectDisposedException` after the original
  startup failure, for example when another process held the tommand runner lock.
