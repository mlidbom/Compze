# Engine, typermedia, transport and tessage abstractions

[renaming-drive-engine-typermedia-transport](pow:95bdf51310fe5cd86412912beb0eb782)
follows the [term sheet](../term-sheet.md).

## Handler registration

The **handler map** is the immutable `HandlerRegistration.TessageHandlerMap` built when registration closes.
A **registered handler** preserves its synchronous or asynchronous form. The public lookups return asynchronous
delegates. The **dynamic observer subscription types** determine which subscriptions the endpoint advertises
for dynamic observers. An observation contains matching tevents in publication order.

| Before | After | Meaning |
|---|---|---|
| `TeventObserverRegistration.EachTevent` | `TeventObserverRegistration.PerTevent` | One observation per matching tevent. |
| `TeventObserverRegistration.EachUnitOfWork` | `TeventObserverRegistration.PerUnitOfWork` | One observation per committed unit of work with matching tevents. |
| `TessageHandlerMap_specification.Answer` | `TessageHandlerMap_specification.Result` | Result of a handler lookup specification's tessage. |
| `declared_by_an_endpoint.TheApplicationsEndpointDeclaration` | `declared_by_an_endpoint.ApplicationEndpointDeclaration` | Declares the same handlers as the plain container. |
| `Given_one_method_declaring_an_applications_handlers_and_observers.TheApplicationsTuery` | `Given_one_method_declaring_an_applications_handlers_and_observers.ApplicationTuery` | Strictly local tuery used in both compositions. |
