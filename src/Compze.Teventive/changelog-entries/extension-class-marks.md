- **Breaking change for compiled consumers: `ITaggregateReferenceCE` is `ITaggregateReferenceMI`, and `TeventSubscriberCE`
  is `TeventSubscriberMI`.** Rebuild against this version. Code that calls `CurrentOrNone`, `SelectExisting`,
  `BeforeHandlers` and `AfterHandlers` as members needs no change. `MI` marks a mixin: extension members that are part of
  the main API of a type of ours.
