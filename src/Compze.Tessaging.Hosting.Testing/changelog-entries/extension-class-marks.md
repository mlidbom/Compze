- **Breaking change for compiled consumers: `EndpointBuilderCE` is `EndpointBuilderTestingExtensions`, and `EndpointCE` is
  `EndpointTestingExtensions`.** Rebuild against this version. Code that calls `LimitAdministrationTeventQueuesTo` and
  `SimulateDowntimeAsync` as members needs no change.
