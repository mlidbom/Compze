# What belongs in Compze.Tessaging.Abstractions?

**Move `EndpointId` and `IEndpointIdentity` together. There is one further case.** A shared .NET API can publish a
navigation for clients to follow. Compze's own `AccountManagement.API` does exactly that. Move the declaration and
composition of `NavigationSpecification` and `NavigationSpecification<TResult>` together, once execution has been
separated from them. The other 85 public types in `Compze.Tessaging` can stay.

## Endpoint identities

| Public type | Verdict | What a contract declares |
|---|---|---|
| `Compze.Tessaging.Endpoints.EndpointId` | **Move** with its two internal converters. | The durable identity of a particular endpoint. Cloyd uses the hub's fixed `EndpointId` to say which publisher's delivery it wants to hear about. |
| `Compze.Tessaging.Endpoints.IEndpointIdentity` | **Move with `EndpointId`.** | A type with a static `Name` and `Id`. Both processes can refer to `IdentityOfTheHubsEndpoint`. The hub uses it as the type argument to its endpoint declaration, and Cloyd reads its `Id`. |

The tooling's `cloyds-topic-lists-over-tevents` branch adds a direct `Compze.Tessaging` reference to
`ClaudeTooling.Hub.Typermedia.Contract` for exactly these two types. The compiled contract confirms both references.
`OnDeliveryStartedOrResumedFrom` is called in Cloyd's endpoint. The contract only declares the identity it passes.
Compze's on-one-machine example puts `DesktopEndpoint` and `IndexerEndpoint` beside their shared tevents for the
same reason. [Hub contract sproj][hub-sproj] · [Shared hub identity][hub-identity] · [Cloyd subscriber][cloyd] ·
[Compze example](../../src/Compze.Tessaging/_docs/on-one-machine.md)

`EndpointId` carries two attributes. `Compze.Tessaging.Endpoints._private.EndpointIdJsonConverter` preserves
System.Text.Json's GUID-string representation for both a value and a dictionary key.
`Compze.Tessaging.Endpoints._private.EndpointIdTypeConverter` converts to and from strings through
`System.ComponentModel.TypeConverter`. Royder found only the attribute on `EndpointId` referencing each converter.
Both can keep their visibility and namespace. `Compze.Contracts` is already referenced by Abstractions.
`IEndpointIdentity` needs only `EndpointId` and `string`. The references to `EndpointConfiguration.Name` and
`EndpointDeclaration<TIdentity>` in the two types' documentation can be reworded. Neither type has an entry to move
in the assemblies' type mappers. [EndpointId](../../src/Compze.Tessaging/Endpoints/EndpointId.cs) ·
[IEndpointIdentity](../../src/Compze.Tessaging/Endpoints/IEndpointIdentity.cs) ·
[Converters](../../src/Compze.Tessaging/Endpoints/_private)

Keep the public namespace `Compze.Tessaging.Endpoints`. Existing consumer source recompiles unchanged because
`Compze.Tessaging` references Abstractions. A contract sproj can then drop its direct reference to the runtime.
This is a source-compatibility claim. A previously compiled assembly records the original defining assembly.

## Typermedia navigations published by a contract

| Public type | Verdict | What a contract declares |
|---|---|---|
| `Compze.Tessaging.Typermedia.NavigationSpecification` | **Move with the generic form after separating execution.** | Starts a navigation with a tuery or tommand and represents a navigation ending in a tommand with no result. `AccountApi.Start` calls its static `Get` factory. |
| `Compze.Tessaging.Typermedia.NavigationSpecification<TResult>` | **Move with the non-generic form after separating execution.** | A navigation with a typed result, composable through `Select`, `Get` and `Post`. `AccountApi.TuerySection.AccountById` returns the steps that get an `AccountResource`. |

`AccountManagement.API` has a direct `Compze.Tessaging` reference. These are its only two type references into
that assembly, both in `_API.cs`. Constructing or extending a navigation sends nothing. `RegisterController` in
the MVC sproj supplies a navigator and calls `NavigateOn`. The distinction matters even though the specification
itself never crosses the wire. The shared assembly publishes a .NET API for reaching the resources. Compze's
navigation documentation explicitly describes this use. [AccountApi](../../samples/AccountManagement/src/AccountManagement.API/API/_API.cs) ·
[AccountManagement.API sproj](../../samples/AccountManagement/src/AccountManagement.API/AccountManagement.API.csproj) ·
[RegisterController](../../samples/AccountManagement/src/AccountManagement.UI.MVC/Views/Register/RegisterController.cs) ·
[Navigation specifications](../../src/Compze.Tessaging/Typermedia/_docs/navigating.md#navigation-specifications)

**Why a file move fails.** Both classes expose `NavigateOn(IRemotableTypermediaNavigator, CancellationToken,
RemoteCallDeadline?)`. Their private step types execute the synchronous and asynchronous calls. Between steps they call
`RemoteCallDeadline.ThrowIfCannotStart`, which throws `RemoteCallCanceledException` or `TessageNotExecutedException`.
Moving the classes intact would pull all four public runtime types into Abstractions. The tessage interfaces used to
*build* the steps, including `IRemotableTuery<TResult>` and both `IAtMostOnceTypermediaTommand` forms, already live
there. [Both specification types](../../src/Compze.Tessaging/Typermedia/NavigationSpecification.cs) ·
[RemoteCallDeadline](../../src/Compze.Tessaging/Typermedia/RemoteCallDeadline.cs)

**Where to split.** Keep both public fnames in `Compze.Tessaging.Typermedia`. Put step construction and composition in
Abstractions and execute the steps in `Compze.Tessaging`, which already has friend access to Abstractions. The step
representation can remain non-public. Keep `NavigationSpecificationTessageExtensions` in the runtime. Its construction
shortcuts already have equivalents in the two public types' factories, and its other methods take a navigator.
`AccountApi` could keep every declaration as written. Existing `navigator.Navigate(specification)` calls can keep
their syntax. An extension in the existing runtime extension class can also preserve ordinary
`specification.NavigateOn(navigator)` calls with the namespace in scope. Replacing an instance member affects member
lookup and binary compatibility, so the navigation split is a separate API decision from the identity move.
[NavigationSpecificationTessageExtensions](../../src/Compze.Tessaging/Typermedia/NavigationSpecificationTessageExtensions.cs)

## What the wire contracts already have

- **Tessages, tevents and links.** Abstractions owns the `ITessage` hierarchy, delivery and transaction markers,
  `Remotable` and `StrictlyLocal` base types, `TessageId`, and the publisher tevent wrapper. The sample's
  `IAccountTevent` extends `IExactlyOnceTevent`. The tooling's `HomepageOfUsage` uses
  `Remotable.NonTransactional.Tueries.NewableResultLink<UsageResources>` in an sproj whose only package reference
  is Abstractions. [Tessage types](../../src/Compze.Tessaging.Abstractions/TessageTypes) ·
  [IAccountTevent](../../samples/AccountManagement/src/AccountManagement.Domain.Tevents/IAccountTevent.cs) ·
  [Usage homepage][usage-homepage]
- **Resources, answers, attributes and failures.** The application supplies the result type, such as
  `AccountResource.Tommand.Register.RegistrationAttemptResult`, and can declare its own validation attributes.
  The assembly type-mapping attribute belongs to `Compze.TypeIdentifiers`. The inventory found no public application
  contract attribute or declared domain exception in `Compze.Tessaging`. Its exceptions report what happened while
  an endpoint or a call was running. [Registration result](../../samples/AccountManagement/src/AccountManagement.API/API/AccountResource.Tommand.Register.RegistrationAttemptResult.cs) ·
  [Validation attributes](../../samples/AccountManagement/src/AccountManagement.API/API/ValidationAttributes) ·
  [Type mappings](../../samples/AccountManagement/src/AccountManagement.API/TypeMappingDeclarations.cs)

## The 85 types that stay

Each namespace below is relative to `Compze.Tessaging`. Counts distinguish generic arities.

| Namespace | Count | What stays and why |
|---|---:|---|
| `Administration` | 17 | `EndpointAdministration`, `IAdministrationTuery<TResult>`, `IAdministrationTommand`, `FailedTessage` and `FailedTessagesPage` (both arities of each), and `HandlingFailure` describe Compze's own inbox administration. `IAdministrationTevent`, both arities of `ITessageTryFailed` and `ITessageMarkedFailed`, and `IAdministrationTeventsMayHaveBeenMissed` report what Compze observed. `ITessagingAdministration`, `IAdministrationNavigator` and `IAdministrationTeventObservationRegistrar` act on the running endpoint. |
| `Endpoints` | 8 | `Endpoint`, `IEndpoint`, `EndpointBuilder`, `EndpointDeclaration<TIdentity>`, `IEndpointEnvironment` and `IEndpointHost` compose and run endpoints. `EndpointConfiguration` derives a connection-string key. `ReadinessTypes` selects which handlers a running endpoint awaits. |
| `Endpoints.BestEffort`, `Endpoints.ExactlyOnce` | 9 | The endpoint, builder, declaration and declaration interface for each delivery model, plus `RetryPolicy`. These implement delivery or configure how the endpoint handles failures. |
| `Endpoints.Discovery` | 4 | `EndpointAddress` is the current transport URI. `IEndpointAddressAnnouncer`, `IEndpointRegistry` and `IEndpointRegistryAndAnnouncer` publish or discover it. The shared desktop/indexer contract uses a durable `EndpointId` across restarts. |
| `Endpoints.Exceptions`, `Engine.Exceptions`, `TessageBus.Exceptions` | 5 | `EndpointAlreadyRunningInAnotherProcessException`, `EndpointNotReadyWithinPatienceException`, `NoHandlerException`, `BestEffortTeventQueueOverflowException` and `NoHandlerForTessageTypeException` report hosting, routing and delivery failures. |
| `Engine`, `Engine.HandlerRegistration`, `Engine.Wiring` | 4 | `ILocalTessagingEngine`, `LocalTessagingEngineBuilder`, `TessageHandlerRoster` and `LocalTessagingEngineRegistrar` compose or execute handlers. |
| `Peers` | 2 | `IPeerMemory` and `RememberedPeer` describe the endpoint's remembered routing state. `RememberedPeer` constructs a `ResolvedAdvertisement` for matching handled types. |
| `TessageBus` | 14 | `HandlingOrder`, `IBestEffortSubscriptionNotifications`, `IDynamicTeventObservers`, `ITessageBusHandlerRegistrar`, and five registrar/extension pairs for best-effort tevents, deferred tommands, exactly-once tevents, exactly-once tommands and tevent observation. These install or order handlers and callbacks. |
| `Transport.NamedPipes`, `Transport.Tcp` | 2 | `NamedPipeEndpointTransportRegistrar` and `TcpEndpointTransportRegistrar` select and configure transports. |
| `Typermedia` | 16 | `IIndependentLocalTypermediaNavigator`, `ILocalTypermediaNavigatorSession`, `IRemotableTypermediaNavigator`, `IRemoteTypermediaCall`, `RemoteCallDeadline` and `NavigationSpecificationTessageExtensions` serve callers or handlers. The five handler registrar/extension types install handlers. `RemoteCallCanceledException`, `EndpointStoppingBeforeExecutionException`, `TessageNotExecutedException`, `TessageHandlerFailedException` and `TessageOutcomeUnknownException` report call outcomes. |
| `Typermedia.Client` | 4 | `TypermediaClient` and `TypermediaClientBuilder` create and use a running client. `MultipleHandlersForTypermediaTypeException` and `NoHandlerForTypermediaTypeException` report its inability to route a call. |

Administration merits a closer look because it has tevents, resources and links of its own.
`ITessagingAdministration.ThisEndpoint` administers the endpoint in its own process. Its tueries and tommands have
internal operations taking `EndpointUnderAdministration`. `FailedTessage` is constructed from an inbox SQL row and
creates a retry tommand for that endpoint. Only Compze emits `IAdministrationTevent` and its subtypes, which are
observed locally and do not implement `ITevent`. A remotely accessible Compze administration API would warrant
revisiting its own contract when that API is designed. [ITessagingAdministration](../../src/Compze.Tessaging/Administration/ITessagingAdministration.cs) ·
[Administration tuery](../../src/Compze.Tessaging/Administration/IAdministrationTuery.cs) ·
[FailedTessage](../../src/Compze.Tessaging/Administration/FailedTessage.cs) ·
[Administration tevents](../../src/Compze.Tessaging/Administration/_AdministrationTevents..Interfaces.cs)

## Coverage

At Compze commit `0fed8df6f`, MSBuild supplied 289 `Compile` items for `Compze.Tessaging`. Counting public C#
type declarations with Roslyn, checking containing-type accessibility and counting partial types once, yielded 89.
The sproj excludes both sets of documentation examples from its assembly. Royder usage searches for all 89 types
against `AccountManagement.API` found only the two navigation specification types. Searches in the samples, tooling's
main checkout and the originating tooling worktree established which sprojs declare each contract and which run it.
Compiled type references in the sample API and hub contract independently confirmed both pairs.

[hub-sproj]: https://github.com/mlidbom/home-claude/blob/7fa1889f90cff0c07d74d2d5384d748651065711/src/ClaudeTooling.Hub.Typermedia.Contract/ClaudeTooling.Hub.Typermedia.Contract.csproj#L10-L13
[hub-identity]: https://github.com/mlidbom/home-claude/blob/7fa1889f90cff0c07d74d2d5384d748651065711/src/ClaudeTooling.Hub.Typermedia.Contract/IdentityOfTheHubsEndpoint.cs
[cloyd]: https://github.com/mlidbom/home-claude/blob/7fa1889f90cff0c07d74d2d5384d748651065711/src/ClaudeTooling.Cloyd.Endpoint/CloydEndpoint.cs#L33
[usage-homepage]: https://github.com/mlidbom/home-claude/blob/13a8213a705eb3247b615cc9d7f9185912d4f543/src/ClaudeTooling.Usage.Contract/HomepageOfUsage.cs
