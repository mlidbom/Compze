# Taggregates

A taggregate is an [aggregate](~/docs/concepts.md#aggregate) whose state changes only by applying the tevents it
publishes. It never sets its own state directly: it publishes a tevent that says what happened, and that tevent's
*applier* changes the state. Every tevent it publishes carries its id.

This page writes one: a `User`, which publishes user tevents like those of the previous pages.

## Its tevents
A taggregate's tevents are rooted in an interface of its own, which inherits `ITaggregateTevent`, the interface every
taggregate's tevents implement. They are nested as on the [tevent naming](tevent-naming.md) page, and follow
[the structure of a taggregate's tevents](tevent-structure.md):

[!code-csharp[](taggregates.cs#tevents)]

`IRegistered` is also an `ITaggregateCreatedTevent`: the tevent that creates a user, and gives it its id. Both
`IRegistered` and `IChangedEmail` are `IPropertyUpdated.IEmail`, as on the [property updated tevents](property-updated-tevents.md)
page.

## Its wrapper tevent
A taggregate publishes each of its tevents inside a *wrapper tevent*, which says which class of taggregate published
it. Every taggregate declares the interface of its wrapper; [taggregate inheritance](taggregate-inheritance.md) shows
what it makes possible.

[!code-csharp[](taggregates.cs#wrapper-tevent)]

## The tevent classes
Something must implement the interfaces. The classes mirror them: a class for each tevent, deriving from
`TaggregateTevent`, and a generic class for the wrapper.

[!code-csharp[](taggregates.cs#tevent-classes)]

Only the tevent that creates a user is given its id. Every other tevent gets it from the user that publishes it.

## The taggregate

[!code-csharp[](taggregates.cs#user)]

* **It derives from `Taggregate<...>`.** The five type arguments are the taggregate's own class, its root tevent
  interface and the class implementing it, and its wrapper tevent interface and the class implementing that.
* **Its constructor takes the `TaggregateDependencies` that Compze supplies, and passes them on.** Compze builds every
  taggregate, and supplies what it needs, such as the clock that stamps its tevents. A taggregate goes into a store,
  which builds it as it is declared to: see [taggregate stores](taggregate-stores.md).
* **It is created empty.** `Register` publishes the tevent that creates it, `Registered`, which gives it its id. Its
  constructor publishes nothing.
* **It declares its tevent routing once, for the class,** with `DeclareAppliers`, stores it in a static field, and
  returns it from its override of the protected `TeventAppliers` property. Every user shares it.
* **`For<T>` routes every tevent assignable to `T` to an applier.** Here registering and changing the email both reach
  the applier of `IPropertyUpdated.IEmail`. The applier is a `static` lambda that gets the user as its first parameter,
  since the routing is shared and holds no state of its own.
* **Its state changes only in its appliers.** `ChangeEmail` doesn't set `Email`: it publishes a tevent, and the applier
  sets it.
* **No public setters, and no public fields,** in the taggregate or in its tevents. Compze rejects such a class the
  first time it is used: a taggregate whose state can change other than by its tevents no longer matches them.
* **A tevent that reaches no applier is an error.** A taggregate's routing can let some go with `IgnoreUnhandled`.

## Using it

A unit of work creates a user through the store that persists users, as [taggregate stores](taggregate-stores.md) shows,
and uses it:

[!code-csharp[](taggregates.cs#using)]

Publishing a tevent applies it at once. The user's `Version` counts its changes: 1 when it is created, and one more for
each tevent it publishes. Every [taggregate store](taggregate-stores.md) persists it, so of two versions of a user, the
higher is the newer.

Each tevent is stamped when it is published, with `UtcTimeStamp`: the time by the clock of the container that built the
taggregate, its `TimeProvider`, in whole microseconds. An applier may read it. A test that registers a
`FakeTimeProvider` in the container controls it.

A taggregate reads the time by the same clock with its protected `UtcNow`, for a time of its own that a tevent records,
such as when a lease it grants expires: `Publish(new Granted(id, expiresAt: UtcNow + term))`. It is in whole microseconds
too, so a tevent published at that moment has that very time as its `UtcTimeStamp`.

## Equality

Two instances of `User` are equal when they are of the same class and have the same id, whatever their states. `Equals`,
`==`, `!=`, sets, dictionaries and `Contains` all compare them so. An instance is one version of a user, so the user as it
was before a change equals the user after it.

* **The class is the instance's actual class.** Where `Cat` and `Dog` [inherit](taggregate-inheritance.md) `Animal`, a cat
  never equals a dog.
* **`==` between two variables of an interface type compares references,** as it does for every interface in C#. Use `Equals`
  there.
* **A user has no id until it is registered,** so until then it equals only itself: comparing it with another user, or
  adding it to a set, throws. Comparing it with `null` works.

## Where its tevents go
Taggregates are persisted by a [taggregate store](taggregate-stores.md). A taggregate that a store persists
publishes its tevents to the handlers of [Tessaging](~/docs/tessaging/in-one-process.md) right after each
publish, inside the unit of work that changes it, as the user tevents on the [introduction](introduction.md) page are
handled.

A taggregate can hold parts of its own: [tomponents](tomponents.md), and [tentities](tentities.md).
