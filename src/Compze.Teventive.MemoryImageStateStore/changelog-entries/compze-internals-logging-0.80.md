- **Requires Compze.Internals.Logging 0.80.0-alpha (was 0.79.0-alpha).** `ILogger.Info`, `ILogger.Debug` and `ILogger.Trace` now
  take an exception, with the same overloads as `ILogger.Warning`. Code that only calls `ILogger` needs no change. If you
  implement `ILogger` yourself, add its nine new members. Compze.Internals.Logging's
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Logging/CHANGELOG.md) describes
  them.
