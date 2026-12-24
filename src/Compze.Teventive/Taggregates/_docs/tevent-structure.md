# The structure of a taggregate's tevents

A taggregate's tevents say what happened to it, and subscribers rely on that: a subscriber to a tevent type gets every tevent
of that type, and nothing else. That holds only while each tevent of a taggregate is one the taggregate published, declared
where the taggregate's tevents are declared. So a taggregate's tevents follow a structure:

* **Only the taggregate publishes its tevents,** with its own `Publish`.
* **Only the taggregate, or a taggregate that inherits it, implements its tevent interfaces.**
* **A taggregate's tevents, their interfaces and their classes, live in one assembly.**
* **Its tevent interfaces have one root, and every other one is nested in the root,** each implementing the tevent interface
  it is nested in.
* **Each of its tevent classes declares exactly one tevent interface,** which extends the one the class it derives from
  declares.
* **A class implements each of its tevent interfaces,** or the taggregate can never publish it.
* **Each property of a tevent class is read back** when a stored or sent tevent is read.

Compze.Teventive's package gives your compiler analyzers that warn of each deviation from this structure, in every project that
references the package, itself or through another package. Each warning says what is wrong and what to do instead, and links to
its section below. A line in your `.editorconfig`'s `[*.cs]` section turns one off, such as
`dotnet_diagnostic.CompzeTeventive0001.severity = none`. Compze.Tessaging.Abstractions' package warns of the nesting of every tevent hierarchy, a taggregate's or any
other: see [tessage types](~/Compze/Tessaging/_docs/tessage-types.md#tevents-nest-only-in-tevents).

## The parts of the structure

A taggregate's tevents have one **root** tevent interface, which directly extends `ITaggregateTevent` or
`ITaggregateTeventWithIdentity`. Every other tevent interface of the taggregate is a **level**, nested in the root, or in a level
below it, and implementing the tevent interface it is nested in, so a subscriber to a level gets every tevent below it. Its name,
read from the root down, says what it is, as the [tevent naming](tevent-naming.md) page shows. Compze's own interfaces, such as
`ITaggregateCreatedTevent` or `IExactlyOnceTevent`, may stand beside what a root or a level extends.

The **tevent classes** mirror the levels: the class that implements the root derives from `TaggregateTevent`, and every other
tevent class derives from it. Each declares exactly one tevent interface, the one it implements, which extends the tevent
interface of the class it derives from: a tevent's interface says in full what it is, and its class only implements it.

[!code-csharp[](tevent-structure.cs#hierarchy)]

A taggregate that [inherits another](taggregate-inheritance.md) publishes the other's tevents too. The root of its own tevents
extends the other's root, such as `ICatTevent : IAnimalTevent`, and its tevent classes derive from the other's.

The levels of a tevent hierarchy may drop their `I`, and are visible nested types: the analyzers turn off the .NET SDK's
warnings about those, CA1715 and CA1034, for them, CA1040 (avoid empty interfaces) for every tevent interface, which may say all
there is to say by its type, and CA1812 for the wrapper tevent classes, whose instances Compze makes.
Every other warning of those kinds stands.

## The warnings of the tevent interfaces

<a id="CompzeTeventive0017"></a>

### CompzeTeventive0017: A nested tevent interface is referred to without its whole nesting

Outside the declaration of the outermost interface, write each level of the tevent interface from that interface down.
For example, a subscriber to `IUserTevent.IProfile.IRenamed` can see from its parameter which profile was renamed.
This applies to plain tevents as well as a taggregate's tevents.

The warning points to the shortened reference, whether it comes from a static import, a type alias or a type visible
through inheritance. Apply **Write the tevent interface's whole nesting** to one reference, or use **Fix all**. From
the command line, run `dotnet format analyzers --diagnostics CompzeTeventive0017 --severity warn`.

<a id="CompzeTeventive0009"></a>

### CompzeTeventive0009: A taggregate's tevents don't have exactly one root

[!code-csharp[](tevent-structure.cs#CompzeTeventive0009)]

The root of a taggregate's tevents, and it alone, directly extends `ITaggregateTevent` or `ITaggregateTeventWithIdentity`, or
the root of the one taggregate its taggregate inherits, so that every tevent of the taggregate is in one hierarchy, read from
that root. `IClosed` is an `ITaggregateTevent` through `IAccountTevent` already: remove `ITaggregateTevent` from what it
extends. `ICatOwnerTevent`'s tevents reach the subscribers of both a cat's tevents and a user's, though a taggregate inherits
one other at most: extend the root of the taggregate it inherits, and where it has something to announce to the other's subscribers,
publish a tevent of its own, which they subscribe to.

<a id="CompzeTeventive0001"></a>

### CompzeTeventive0001: A taggregate's tevent interface other than its root is not nested in the root

[!code-csharp[](tevent-structure.cs#CompzeTeventive0001)]

`IRenamedByAdministrator` is a `IUserTevent.IProfile.IRenamed`, so every subscriber to a user's renaming gets it, though the
user's root doesn't show it.

* **If the taggregate publishes it,** nest it in the level it extends: `IUserTevent.IProfile.IRenamed.IByAnAdministrator`.
* **If something else publishes it,** it is no tevent of the taggregate. Root it in a tevent hierarchy of its own, and have
  a subscriber that wants both subscribe to both:

[!code-csharp[](tevent-structure.cs#a-tevent-of-its-own)]

<a id="CompzeTeventive0002"></a>

### CompzeTeventive0002: A tevent interface nested in a taggregate's tevent interface doesn't implement it

[!code-csharp[](tevent-structure.cs#CompzeTeventive0002)]

`IEmail` reads as a property update, yet a subscriber to `IPropertyUpdated` never gets it. Have it extend the tevent interface
it is nested in, or a level below that one:

[!code-csharp[](tevent-structure.cs#CompzeTeventive0002-fixed)]

<a id="CompzeTeventive0010"></a>

### CompzeTeventive0010: The root of a taggregate's tevents has no levels nested in it

[!code-csharp[](tevent-structure.cs#CompzeTeventive0010)]

A root holds its taggregate's tevents, each nested in it, so that it shows in one place everything the taggregate publishes. A
hierarchy declared flat warns at each of its interfaces: nest `IAccountClosed` in `IAccountTevent`, as
`IAccountTevent.IClosed`. The root of the own tevents of a taggregate that inherits another has its levels nested in it too; a
taggregate that publishes no tevents of its own needs no root of its own. For a base taggregate, pull up into its root the
tevents that the taggregates inheriting it share. Suppress the warning only if that base taggregate truly publishes nothing.

<a id="CompzeTeventive0003"></a>

### CompzeTeventive0003: A taggregate's tevent interface extends a tevent interface of a taggregate its taggregate neither is nor inherits

[!code-csharp[](tevent-structure.cs#CompzeTeventive0003)]

A taggregate's tevent interface directly extends only tevent interfaces of its own taggregate, or of a taggregate its taggregate
inherits; Compze's own interfaces don't count. An account's closing is now a `IUserTevent.IProfile`, so every subscriber to a
user's profile gets it, though no user published it. If the two taggregates have something in common, declare it in the tevents
of each, or make it a [shared tomponent](shared-tomponents.md) of each.

## The warnings of the tevent classes

<a id="CompzeTeventive0004"></a>

### CompzeTeventive0004: A class implements a taggregate's tevent without being one of that taggregate's tevent classes

[!code-csharp[](tevent-structure.cs#CompzeTeventive0004)]

A taggregate publishes only instances of its own tevent classes, which derive from the class that implements its root. An
instance of any other class notifies every subscriber of something that never happened to the taggregate.

* **If the taggregate is to publish it,** derive it from the class that implements the root, here `UserTevent`.
* **If it stands in for the taggregate's tevent in a test,** have the taggregate publish the real one.
* **If something else publishes it,** root it in a tevent hierarchy of its own.

<a id="CompzeTeventive0005"></a>

### CompzeTeventive0005: A tevent class is declared in another assembly than its taggregate's tevent interfaces

A taggregate's tevents, their interfaces and their classes, are declared in one assembly, so that one place shows everything the
taggregate publishes. A tevent class in another assembly that implements a level of `IUserTevent` belongs in the assembly that
declares `IUserTevent`. If something in its own assembly publishes it, it is no tevent of the taggregate: root it in a tevent
hierarchy of its own.

A taggregate that inherits another, in an assembly of its own, declares its own tevents there, rooted in an interface that
extends the other's root.

<a id="CompzeTeventive0011"></a>

### CompzeTeventive0011: A tevent class doesn't declare exactly one tevent interface

[!code-csharp[](tevent-structure.cs#CompzeTeventive0011)]

Subscribers get tevents by their interfaces, so a tevent's interface says in full what it is, and its class only implements it.
What `RenamedByAdministrator` is apart from a renaming, no subscriber can tell: give it a tevent interface of its own,
extending `IUserTevent.IProfile.IRenamed`. What `RegisteredAndRenamed` is, its class alone says: declare one tevent interface
that extends both, and have the class implement it.

<a id="CompzeTeventive0012"></a>

### CompzeTeventive0012: A tevent class's tevent interface doesn't extend the tevent interface of the class it derives from

[!code-csharp[](tevent-structure.cs#CompzeTeventive0012)]

`Registered` is a profile tevent by its class, but not by its interface, so a subscriber to `IUserTevent.IProfile` never gets
it. Have its tevent interface extend the one of the class it derives from, or derive it from the class that implements the
tevent interface its own extends.

<a id="CompzeTeventive0015"></a>

### CompzeTeventive0015: A taggregate's tevent interface has no tevent class

[!code-csharp[](tevent-structure.cs#CompzeTeventive0015)]

The taggregate publishes only instances of its tevent classes, and no class implements `IOrderTevent.IShipped`, so it can never
publish one, and a subscriber to it never gets one. The warning is at each tevent interface with no tevent interface nested in
it that no class implements; one with tevent interfaces nested in it is implemented by their classes.

Apply the code fix, which adds the class. It declares the interface and derives from the class of the interface it is nested
in, nested in that class, with a constructor parameter stored in a get-only property for each property of the interface, which
Compze's serializer reads back:

[!code-csharp[](tevent-structure.cs#CompzeTeventive0015-fixed)]

Where the interfaces it is nested in have no class either, it adds theirs too, abstract, and where the root has none, the root's,
in a new file beside the root's. The class of a created tevent takes the taggregate's id, for the constructor of the class it
derives from that takes it. The code fix only adds: it changes no existing code, and writes no type id. In Rider or Visual Studio
it is on the warning, for one interface or every one in the file, the project or the solution; from the command line, in the
folder of the project or the solution: `dotnet format analyzers --diagnostics CompzeTeventive0015 --severity warn`.

<a id="CompzeTeventive0016"></a>

### CompzeTeventive0016: A tevent class's property is not read back when a stored or sent tevent is read

[!code-csharp[](tevent-structure.cs#CompzeTeventive0016)]

In `RenamedOnce`, the constructor parameter `newName` sets the field that `Name` returns. Compze's serializer writes
`Name`, but when it reads the tevent back from the store or at another endpoint, it has no value for `newName`.
The original name is lost. A public get-only auto-property, `public string Name { get; } = newName;`, preserves it.

Compze restores public properties with a setter (including a private setter or an init accessor), get-only auto-properties,
and properties bound by name to a parameter of the constructor it uses. A getter that reads only those properties and
constants can reproduce its value on read-back. For example, `BegunAt => At` needs only the stored `At`.
For `BegunAt => Task.GivenAt`, the serializer must restore both `Task` on the tevent and `GivenAt` on that task.
A method call or a computed member such as `At.Date` still warns. A getter that returns a literal, `null`, `default`,
an enum member or an empty collection (`[]`) also needs no stored value.

Compze skips explicit interface implementations when it writes a tevent. The same getter rule applies to them.
In the second example, the class itself is called `Name`, so C# requires the interface property `Name` to be explicit.
The serializer restores `StoredName`, and the explicit getter returns it.

## The warning of publishing

<a id="CompzeTeventive0007"></a>

### CompzeTeventive0007: A taggregate's tevent is published from outside the taggregate

[!code-csharp[](tevent-structure.cs#CompzeTeventive0007)]

Only the taggregate publishes its tevents, with its own `Publish`: that sets the taggregate's id, its version and the time
on the tevent, applies the tevent to the taggregate, and has the [taggregate store](taggregate-stores.md) persist it. Published
through `IUnitOfWorkTeventPublisher`, `IIndependentTeventPublisher`, or a tommand handler returning a `TommandHandlerResult`,
it would change no taggregate, and notify every
subscriber of something that never happened to one. Only this warning stops it: Tessaging publishes the tevent as it
publishes any other. The warning can't see a taggregate's tevent held as an `ITevent`, nor code built without Compze's analyzers.

* **Have the taggregate publish it:** get the taggregate for update in a unit of work, and call its method that publishes
  the tevent.
* **If what happened is no change to the taggregate,** it is a tevent of whatever publishes it: root it in a tevent hierarchy
  of its own.

## The warning of serialization samples

<a id="CompzeTeventive0018"></a>

### CompzeTeventive0018: A taggregate's tevent is sampled without its taggregate class

A taggregate gives each tevent it publishes its id, its version and the time, and wraps it in its own wrapper, and an endpoint
stores it so. The `Tessage(tessage)` of Compze.Tessaging.Testing knows nothing of taggregates, so listing a taggregate's tevent
with it makes a [serialization sample](~/docs/serialized-data/serialized-data-versions.md#serialization-samples) of a form that
no endpoint stores, which guards nothing.

* **List it with the taggregate class that publishes it:** `Tessage<User>(new UserTevent.Profile.Renamed("Ada"))`, with the package
  Compze.Teventive.Tessaging.Testing.
