- **Breaking change for compiled consumers: the classes that hold the registrars' extension members end in `MI`, for
  mixin, where they ended in `CE`.** Rebuild against this version. Code that calls `ForTommand`, `ForTevent` and `ForTuery`
  as members needs no change. The nine are `IBestEffortTeventHandlerRegistrarMI`, `IDeferredTommandHandlerRegistrarMI`,
  `IExactlyOnceTeventHandlerRegistrarMI`, `IExactlyOnceTommandHandlerRegistrarMI`,
  `INonTransactionalAtLeastOnceTommandHandlerRegistrarMI`, `INonTransactionalTypermediaTommandHandlerRegistrarMI`,
  `ITeventObservationRegistrarMI`, `ITueryHandlerRegistrarMI` and `ITypermediaTommandHandlerRegistrarMI`.
  `NavigationSpecificationTessageExtensions` is `NavigationSpecificationTessageMI`.
