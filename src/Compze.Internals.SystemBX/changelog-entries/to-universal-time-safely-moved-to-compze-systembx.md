- **Breaking: removed `DateTimeBX.ToUniversalTimeSafely()`, which moved to Compze.SystemBX as `ToUniversalTimeRequiringKind()`.**
  It behaves the same: an `ArgumentException` when the time's `Kind` is Unspecified, otherwise `ToUniversalTime()`. Call
  `ToUniversalTimeRequiringKind()` in its place, with `using Compze.SystemBX;`.
- **Requires newer minor versions of other Compze packages:** Compze.SystemBX 0.7.0-beta (was 0.6.0-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
