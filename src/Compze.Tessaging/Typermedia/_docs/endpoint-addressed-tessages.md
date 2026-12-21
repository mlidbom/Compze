# An API that several endpoints serve

A [tuery](~/docs/concepts.md#tuery) or [tommand](~/docs/concepts.md#tommand) normally goes to the only endpoint that
handles its type. But several endpoints can serve one API. Think of an editor that runs once for each open project: every
running editor can open a document, and a caller wants one particular editor to do it. The type alone can't say which.

An *endpoint-addressed* tuery or tommand can. It carries the `EndpointId` of the only endpoint that executes it, as a URL
carries its host. The navigator sends it there.

## Declaring the tueries and tommands

Inherit the endpoint-addressed base class of the kind you need, and pass it the endpoint:

[!code-csharp[](endpoint-addressed-tessages.cs#tessages)]

| Kind | Base class |
|---|---|
| Remotable tuery | `Remotable.NonTransactional.Tueries.EndpointAddressedTuery<TResult>` |
| At-most-once typermedia tommand | `Remotable.AtMostOnce.EndpointAddressedTypermediaTommand`, or `...EndpointAddressedTypermediaTommand<TResult>` |
| Non-transactional typermedia tommand | `Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand`, or `...EndpointAddressedTypermediaTommand<TResult>` |

Each implements `IEndpointAddressedTypermediaTessage`, whose `Endpoint` is set when the tessage is created and never
changes. A class that can't inherit the base class implements `IEndpointAddressedTuery<TResult>`,
`IEndpointAddressedTypermediaTommand` or `IEndpointAddressedTypermediaTommand<TResult>` itself.

The kinds are otherwise those of [Declaring a typermedia API](declaring-an-api.md#the-kinds-of-typermedia-tessage), and
are handled the same way.

## The resources fill in the endpoint

A resource knows which endpoint it belongs to, just as an account resource knows its account's id, and creates its links
and forms with it:

[!code-csharp[](endpoint-addressed-tessages.cs#resources)]

A handler gets its own endpoint's id as a dependency, and passes it to the resources it returns:

[!code-csharp[](endpoint-addressed-tessages.cs#editor_endpoint)]

Each instance needs an `EndpointId` of its own. This editor's id lasts as long as its process. An instance that others
should still reach after it restarts stores its id, and uses it again. So does one that exactly-once endpoints discover:
they store every endpoint they discover as a [known peer](~/Compze/Tessaging/_docs/delivery-guarantees.md), and a new id
at each start would add another each time.

## Navigating it

The code that navigates the API never names an endpoint. Here the first two steps lead to the directory of running
editors, and the last two to the editor that has the project open:

[!code-csharp[](endpoint-addressed-tessages.cs#navigating)]

## Where the first link comes from

One endpoint that everyone can reach by type knows the others, and returns resources that lead to them. Here it is a
directory of the running editors:

[!code-csharp[](endpoint-addressed-tessages.cs#directory_api)]

[!code-csharp[](endpoint-addressed-tessages.cs#directory_endpoint)]

Each editor adds itself once it has started:

[!code-csharp[](endpoint-addressed-tessages.cs#adding_editor)]

## What to expect

- **Only the endpoint it is addressed to executes it.** That holds when the navigating endpoint handles the type itself
  too. An endpoint that receives a tuery or tommand addressed to another rejects it before any handler runs, and the
  caller gets a `TessageNotExecutedException`.
- **It waits for its endpoint.** If the endpoint isn't connected, the navigation waits for it within the navigating
  endpoint's handler-availability timeout, and then fails with a `NoHandlerForTypermediaTypeException` that names it. See
  [Readiness and waiting sends](~/Compze/Tessaging/_docs/readiness-and-waiting-sends.md).
- **It survives a restart.** An endpoint that restarts with the same id gets a new network address, and a tuery or tommand
  created before the restart reaches it there.
- **A `TypermediaClient` can be connected to several endpoints that serve the same API.** Its navigator sends each
  endpoint-addressed tuery and tommand to the right one, and fails at once if it isn't connected to that endpoint.
