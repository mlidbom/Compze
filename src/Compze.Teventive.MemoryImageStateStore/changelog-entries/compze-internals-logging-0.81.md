- **Requires Compze.Internals.Logging 0.81.0-alpha (was 0.79.0-alpha).** Code that only calls `ILogger` and `IActivityScope` needs
  no change. Compze.Internals.Logging's
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Logging/CHANGELOG.md) describes
  what is new:
  - **`ILogger.Info`, `ILogger.Debug` and `ILogger.Trace` now take an exception,** with the same overloads as `ILogger.Warning`.
    If you implement `ILogger` yourself, add its nine new members.
  - **An activity can fail without an exception,** with the new `IActivityScope.Fail(string reason)`. If you implement
    `IActivityScope` yourself, add that member.
  - **`IActivityScope.Fail(Exception exception)` now logs the exception's message after its type.** If your code, your tests or a
    log monitor look for the text of that line, check it.
