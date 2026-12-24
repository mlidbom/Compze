# Declaring a typermedia API

A typermedia API is made of *resources*: the .NET types its tueries and tommands return. A resource
carries its data, and also what a caller can do next: the tueries that get related resources, its *links*, and the
tommands that act on it, its *forms*. A caller never assembles a request from an identifier and a URL template: it takes
the link or the form from the resource it holds, and the compiler checks that it exists.

## Links and forms

An account resource, the link that gets it, and the tommands that act on accounts:

[!code-csharp[](declaring-an-api.cs#resource)]

[!code-csharp[](declaring-an-api.cs#tommands)]

`AccountResource.ChangeEmail` is a form returned already filled in with what the resource knows, the account's id: the
caller supplies only what is its to supply. A tommand that declares a result, as `OpenAccountTommand` and
`ChangeEmailTommand` do, returns it to its caller; one that declares none, as `SendPasswordResetEmailTommand`, returns
nothing. `SendPasswordResetEmailTommand` is a non-transactional tommand: its handler sends an email, which no transaction
could roll back, so it runs outside any: see [Serving the API](#serving-the-api).

The name of each type says what it is. A tuery's or tommand's begins with its verb and ends in `Tuery` or `Tommand`:
`GetAccountTuery` returns one thing, a `List…Tuery` several, and `OpenAccountTommand` acts. What they return ends in
`Resource`, or in `Page`. The members that create them are named for where they lead or what they do:
`AccountsStartResource.Account` and `AccountsStartResource.OpenAccount`.

A resource crosses between endpoints serialized, so its state is properties the serializer can set, as in the
tessages above. Its links and forms can be methods, which create them from that state.

You can add a member to a result, such as a display name on `AccountResource`. A client whose version of the
resource lacks it still reads the account id and email. If you add an option to `ChangeEmailTommand` or
`GetAccountTuery`, upgrade the serving endpoint before callers send it. An endpoint that cannot read the option rejects
the call before the handler runs. See [Evolving a tapi](~/Compze/Tessaging/_docs/endpoints.md#evolving-a-tapi).

## The kinds of typermedia tessage

A typermedia tessage is executed: its caller waits for the handler to run and gets its result. Each kind is declared by
inheriting a base class, from `Compze.Tessaging.TessageTypes`:

| Kind | Declared by inheriting | Executed |
|---|---|---|
| Remotable tuery | `Remotable.NonTransactional.Tueries.Tuery<TResult>` | By the endpoint that serves it, for code in that endpoint and in others. |
| At-most-once typermedia tommand | `Remotable.AtMostOnce.AtMostOnceTypermediaTommand`, or `...AtMostOnceTypermediaTommand<TResult>` | By the endpoint that serves it, for code in that endpoint and in others, in a unit of work. |
| Non-transactional typermedia tommand | `Remotable.NonTransactional.Tommands.TypermediaTommand`, or `...TypermediaTommand<TResult>` | By the endpoint that serves it, for code in that endpoint and in others, outside any transaction. |
| Strictly-local tuery | `StrictlyLocal.Tueries.StrictlyLocalTuery<TTuery, TResult>` | In its own process: see [Typermedia in one process](in-one-process.md). |
| Strictly-local tommand | `StrictlyLocal.Tommands.StrictlyLocalTommand`, or `...StrictlyLocalTommand<TResult>` | In its own process. |

The TessageBus's exactly-once tommand is not among them: it is sent, and its sender doesn't wait for it to be handled,
see [Tessage types](~/Compze/Tessaging/_docs/tessage-types.md).

## The start

Every API has a front door, the resource a caller starts from. A `NewableResultLink<TResult>` is a tuery that creates its
result itself, with the result type's parameterless constructor, so getting the start takes no round trip:

[!code-csharp[](declaring-an-api.cs#start)]

The start's links and forms lead to everything else the API offers, so a caller that knows `AccountsApi.Start` can reach
all of it.

## Serving the API

An endpoint serves an API by handling its tueries and tommands, each kind in an override of its declaration:

[!code-csharp[](declaring-an-api.cs#serving_endpoint)]

- **A tuery handler gets a scope, and no transaction:** a tuery changes nothing. Its handler can run twice for one call: see
  [What a navigation guarantees](navigating.md#what-a-navigation-guarantees).
- **An at-most-once tommand's handler runs in a unit of work of its own:** its transactional effects commit when it
  returns, and roll back if it throws.
- **A non-transactional tommand's handler runs outside any unit of work,** in a scope with no transaction, as a tuery's
  does: for a tommand that acts outside the database, such as sending an email, starting a process or running Git, which a
  unit of work would hold a transaction open around and roll back after 45 seconds. It is registered in its own override,
  `RegisterNonTransactionalTypermediaTommandHandlers`. It runs once for each post and is never run again, so a failure
  leaves done what it did before it threw. The call's deadline is its time limit: see
  [What a navigation guarantees](navigating.md#what-a-navigation-guarantees). To record something before it acts, it
  executes a strictly-local tommand through `IIndependentLocalTypermediaNavigator`, which commits in a unit of work of its
  own: see [Typermedia in one process](in-one-process.md).
- **Dependencies are parameters,** up to fifteen, each resolved from the handler's scope. What the handler runs in can be
  one of them: an `IUnitOfWorkResolver` for a handler that runs in a unit of work, an `IScopeResolver` for any handler. One
  that needs more than fifteen resolves the others from it. A non-transactional tommand's handler may also take the
  call's `CancellationToken` as its last parameter. An endpoint checks them all when it is built: see
  [What handlers depend on](~/Compze/Tessaging/_docs/endpoints.md#what-handlers-depend-on).
- **Exactly one handler for each type.** Declaring a second one fails when it is declared. Across endpoints, when two
  connected endpoints serve the same type, navigating to it waits for that to resolve, and fails, naming both, when it
  doesn't within the navigating endpoint's handler-availability timeout. An API that several endpoints are meant to serve
  addresses each tuery and tommand to one of them: see [An API that several endpoints serve](endpoint-addressed-tessages.md).

Best-effort and exactly-once endpoints serve typermedia alike. A tuery or tommand crosses between endpoints like any
tessage, so the API's tueries and tommands are mapped to type identities, and both the serving endpoint and the endpoints
that navigate it require those mappings: see [type identities](~/Compze/Tessaging/_docs/endpoints.md#type-identities).
The resources need no mapping.

The resources, tueries and tommands belong in the [tapi](~/docs/concepts.md#tapi) of the subsystem that serves them: an
assembly that needs only Compze.Tessaging.Abstractions, which the serving endpoint and the code that navigates it both
reference.

[Navigating a typermedia API](navigating.md) shows how code navigates it.
