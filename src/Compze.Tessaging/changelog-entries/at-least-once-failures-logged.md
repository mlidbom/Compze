- **An at-least-once tommand's failed handling attempts are logged, as a transactional handler's are:** a warning with
  the exception for each failed attempt that is retried, and an error when the retry policy gives up and the tommand is
  marked failed. Only a timeout was logged before.
