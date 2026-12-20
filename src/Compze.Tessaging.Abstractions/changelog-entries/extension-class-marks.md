- **Breaking change for compiled consumers: `PublisherTeventCE` is `PublisherTeventMI`.** Rebuild against this version. Code
  that calls `SelectTevents()` as a member needs no change. `MI` marks a mixin: extension members that are part of the
  main API of a type of ours.
