# Tessage types: the type is the contract

Every tessage is an instance of a .NET type, and that type says everything about it: its kind, who may receive it,
whether it may leave its process, and what its delivery guarantees. The interfaces it implements, all in the
`Compze.Tessaging.TessageTypes` namespace, are how it says so.

## Tevents: interfaces in a hierarchy

A tevent says that something happened. Declare tevents as interfaces that inherit each other, each adding the meaning
that sets it apart:

[!code-csharp[](tessage-types.cs#tevent_hierarchy)]

Classes implement them. Only the code that publishes a tevent knows its class:

[!code-csharp[](tessage-types.cs#tevent_classes)]

### Routing by type

A tevent is delivered to every handler whose subscribed type it is compatible with: the rule is .NET's own type
compatibility, so routing is polymorphism. Given these subscriptions:

[!code-csharp[](tessage-types.cs#routing_by_type)]

| Published | `IAccountTevent` handler | `IAccountRegistered` handler | `IAccountImported` handler |
|---|---|---|---|
| `AccountRegistered` | ✔ | ✔ | |
| `AccountImported` | ✔ | ✔ | ✔ |
| `AccountEmailChanged` | ✔ | | |

That is what makes a hierarchy of tevents worth designing: a subscriber says precisely what it cares about, and keeps
receiving it whatever is added later. A new kind of registration, `IAccountRegisteredBySupport : IAccountRegistered`,
reaches the `IAccountRegistered` subscribers with no change to them. Routing configuration, and type checks in
handlers, have nothing left to do.

> [!TIP]
> Subscribe to interfaces, never to tevent classes. A subscriber to a class misses every tevent of the classes added
> later, and the classes are the publisher's implementation detail to refactor as it likes.

Designing a hierarchy of tevents, for an entity that publishes them, is what
[Teventive](~/Compze/Teventive/Taggregates/_docs/definition.md) is about.

### Tevents nest only in tevents

A tevent hierarchy is named by nesting its interfaces, each in the tevent interface it is a kind of, as the
[tevent naming](~/Compze/Teventive/Taggregates/_docs/tevent-naming.md) page shows: read from its root down, a tevent's name
says what it is, and everything nested in a tevent interface is a kind of it, which a subscriber to it gets.
Compze.Tessaging.Abstractions' package gives your compiler analyzers that warn of what breaks that nesting, in every project
that references the package, itself or through another package. A line in your `.editorconfig`'s `[*.cs]` section turns one off,
such as `dotnet_diagnostic.CompzeTeventive0013.severity = none`.

<a id="CompzeTeventive0013"></a>

#### CompzeTeventive0013: A tevent interface is nested in a type that is no tevent interface

[!code-csharp[](tevent-nesting.cs#CompzeTeventive0013)]

A class groups nothing a subscriber can subscribe to, and its name reads as part of the tevent's. If the tevent is a kind of
another tevent, nest it in that tevent's interface, and have it extend that interface. If it roots tevents of its own,
declare it in a namespace.

<a id="CompzeTeventive0014"></a>

#### CompzeTeventive0014: An interface that is no tevent is nested in a tevent interface

[!code-csharp[](tevent-nesting.cs#CompzeTeventive0014)]

`IAccountTevent.INamed` reads as a kind of account tevent, yet it is none. Where it says what several tevents have in
common, make it a tevent interface that extends the one it is nested in, and nest those tevents in it, so that a subscriber
to it gets them all:

[!code-csharp[](tevent-nesting.cs#CompzeTeventive0014-fixed)]

An interface that is no tevent belongs outside the hierarchy.

### What a tevent's type promises about its delivery

Three interfaces declare how far a tevent travels and what its delivery guarantees. The publisher and the subscribers
choose none of it:

[!code-csharp[](tessage-types.cs#delivery_contracts)]

| The tevent implements | It travels | Its delivery |
|---|---|---|
| `ITevent` | Within the process that publishes it. | Its handlers there run within the publisher's transaction. |
| `IRemotableTevent` | Also to the endpoints that subscribe to it. | Best-effort: no store, no deduplication, no retries. |
| `IExactlyOnceTevent` | Also to the endpoints that subscribe to it. | Exactly once: stored in the publisher's transaction, deduplicated by its `Id`, its handling retried when it fails. |

[Delivery guarantees](delivery-guarantees.md) says what each guarantee means in full.

## Tommands: exactly one handler

A tommand tells its one handler to do something. An exactly-once tommand's transactional effects commit once.
The `Remotable.ExactlyOnce.Tommand` base class supplies the identity used for deduplication.

[!code-csharp[](tessage-types.cs#tommand)]

It is sent through `IUnitOfWorkTommandSender` or `IIndependentTommandSender`, which exactly-once endpoints provide: see
[Endpoints](endpoints.md).

For a step that acts outside the database, declare an `IAtLeastOnceTommand` and give it a stable `TessageId`.
The same senders admit it durably. Its outside method can run again and its result commits once.
[Nontransactional tommand handlers](nontransactional-tommand-handlers.md)

Typermedia has tommands of its own, whose callers wait for them to be handled, and may get a result: strictly-local
tommands, executed in-process, and two kinds of remotable typermedia tommand, executed by the endpoint that serves them:
at-most-once typermedia tommands, in a unit of work, and non-transactional typermedia tommands, outside any: see
[Typermedia](~/Compze/Tessaging/Typermedia/_docs/introduction.md).

## Tueries: a question with one answer

A tuery asks its one handler for an answer, and changes nothing. Its type declares the type of its result:

[!code-csharp[](tessage-types.cs#tuery)]

Tueries are Typermedia's: see [Typermedia](~/Compze/Tessaging/Typermedia/_docs/introduction.md).

## One handler, and declarations that fail loud

A tommand type and a tuery type have exactly one handler each: declaring a second handler for one fails when it is
declared. A tevent type has any number.

The framework also refuses a type that contradicts itself, such as one that is both a tommand and a tevent, or both
remotable and strictly local. It checks a type the first time the type is sent or subscribed to. To check a whole
vocabulary at once, from a test, point `TessageTypeDesignRules` at the assemblies that declare it:

[!code-csharp[](tessage-types.cs#checking_the_vocabulary)]

It reports every violating type in one failure.
