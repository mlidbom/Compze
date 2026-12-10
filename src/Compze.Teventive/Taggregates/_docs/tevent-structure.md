# The structure of a taggregate's tevents

> [!NOTE]
> The rules on this page are under review. Until they are settled, their warnings, CompzeTeventive0001 to
> CompzeTeventive0008, are off by default. A line for each in your `.editorconfig` turns it on:
>
> ```ini
> [*.cs]
> dotnet_diagnostic.CompzeTeventive0001.severity = warning
> ```

A taggregate's tevents say what happened to it, and subscribers rely on that: a subscriber to a tevent type gets every tevent
of that type, and nothing else. That holds only while each tevent of a taggregate is one the taggregate published, declared
where the taggregate's tevents are declared. So a taggregate's tevents keep to a structure:

* **Only the taggregate publishes its tevents,** with its own `Publish`.
* **Only the taggregate, or a taggregate that inherits it, implements its tevent interfaces.**
* **A taggregate's tevents, their interfaces and their classes, live in the assembly of its tevent hierarchy,** beside the
  taggregate.
* **Each of its tevent interfaces is nested in its root tevent interface,** or in a level below the root, and is a level
  below the one it is nested in.

Compze.Teventive's package gives your compiler analyzers that warn of each deviation from this structure, in every project that references the package, itself or through another package: off by default for now, as the note above says.
Each warning says what is wrong and what to do instead, and links to its section below.

## The parts of the structure

A taggregate's **tevent hierarchy** is its **root** tevent interface, which extends `ITaggregateTevent`, and the
**levels** nested in it. A level extends the level it is nested in, or a level below that one, so a subscriber to a level gets
every tevent below it. Its name, read from the root down, says what it is, as the [tevent naming](tevent-naming.md) page
shows. The **tevent classes** mirror the levels: the class that implements the root derives from `TaggregateTevent`, and
every other tevent class derives from it.

[!code-csharp[](tevent-structure.cs#hierarchy)]

A taggregate that [inherits another](taggregate-inheritance.md) publishes the other's tevents too. It roots its own tevents in
an interface that extends the other's root, such as `ICatTevent : IAnimalTevent`, and its tevent classes derive from the
other's.

The levels of a tevent hierarchy may drop their `I`, and are visible nested types: the analyzers turn off the .NET SDK's
warnings about those, CA1715 and CA1034, for them, and CA1812 for the wrapper tevent classes, whose instances Compze makes.
Every other warning of those kinds stands.

## The warnings

<a id="CompzeTeventive0001"></a>

### CompzeTeventive0001: A tevent interface extends a level of a taggregate's tevent hierarchy from outside it

[!code-csharp[](tevent-structure.cs#CompzeTeventive0001)]

`IRenamedByAnAdministrator` is a `IUserTevent.IProfile.IRenamed`, so every subscriber to a user's renaming gets it, though the
user's hierarchy doesn't show it.

* **If the taggregate publishes it,** nest it in the level it extends: `IUserTevent.IProfile.IRenamed.IByAnAdministrator`.
* **If something else publishes it,** it is no tevent of the taggregate. Root it in a tevent hierarchy of its own, and have
  a subscriber that wants both subscribe to both:

[!code-csharp[](tevent-structure.cs#a-tevent-of-its-own)]

<a id="CompzeTeventive0002"></a>

### CompzeTeventive0002: A type nested in a level of a taggregate's tevent hierarchy is no level below it

[!code-csharp[](tevent-structure.cs#CompzeTeventive0002)]

Everything nested in a level is a level below it. `PropertyUpdated` is a class, so a subscriber can't subscribe to every
property update of an account. Make it a level:

[!code-csharp[](tevent-structure.cs#CompzeTeventive0002-fixed)]

A type that isn't a tevent of the hierarchy belongs outside it.

<a id="CompzeTeventive0003"></a>

### CompzeTeventive0003: A tevent interface extends the tevent hierarchy of another taggregate

[!code-csharp[](tevent-structure.cs#CompzeTeventive0003)]

An account's closing is now a `IUserTevent.IProfile`, so every subscriber to a user's profile gets it, though no user
published it. If the two taggregates have something in common, declare it in the hierarchy of each, or make it a
[shared tomponent](shared-tomponents.md) of each.

<a id="CompzeTeventive0004"></a>

### CompzeTeventive0004: A class implements a taggregate's tevent without being one of that taggregate's tevent classes

[!code-csharp[](tevent-structure.cs#CompzeTeventive0004)]

A taggregate publishes only instances of its own tevent classes, which derive from the class that implements its root. An
instance of any other class tells every subscriber of something that never happened to the taggregate.

* **If the taggregate is to publish it,** derive it from the class that implements the root, here `UserTevent`.
* **If it stands in for the taggregate's tevent in a test,** have the taggregate publish the real one.
* **If something else publishes it,** root it in a tevent hierarchy of its own.

<a id="CompzeTeventive0005"></a>

### CompzeTeventive0005: A tevent class is declared in another assembly than its taggregate's tevent hierarchy

A taggregate's tevents, their interfaces and their classes, are declared in the assembly of its tevent hierarchy, beside the
taggregate that publishes them, so that one place shows everything it publishes. A tevent class in another assembly that
implements a level of `IUserTevent` belongs in the assembly that declares `IUserTevent`. If something in its own assembly
publishes it, it is no tevent of the taggregate: root it in a tevent hierarchy of its own.

A taggregate that inherits another, in an assembly of its own, declares its own tevents there, rooted in an interface that
extends the other's root.

<a id="CompzeTeventive0006"></a>

### CompzeTeventive0006: A class implements the tevents of two taggregates

[!code-csharp[](tevent-structure.cs#CompzeTeventive0006)]

A taggregate publishes only its own tevents, so an instance of this class is a tevent one of them never published. Implement
the tevents of one taggregate only, and where the other has something to say of the same thing, give it a tevent of its own.

<a id="CompzeTeventive0007"></a>

### CompzeTeventive0007: A taggregate's tevent is published from outside the taggregate

[!code-csharp[](tevent-structure.cs#CompzeTeventive0007)]

Only the taggregate publishes its tevents, with its own `Publish`: that sets the taggregate's id, its version and the time
on the tevent, applies the tevent to the taggregate, and has the [taggregate store](taggregate-stores.md) keep it. Published
through `IUnitOfWorkTeventPublisher` or `IIndependentTeventPublisher`, it changes no taggregate, and tells every subscriber
of something that never happened to one.

* **Have the taggregate publish it:** get the taggregate for update in a unit of work, and call its method that publishes
  the tevent.
* **If what happened is no change to the taggregate,** it is a tevent of whatever publishes it: root it in a tevent hierarchy
  of its own.

<a id="CompzeTeventive0008"></a>

### CompzeTeventive0008: A tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate

[!code-csharp[](tevent-structure.cs#CompzeTeventive0008)]

Only the root of the own tevents of a taggregate that inherits another extends that other's root, and its assembly declares
the inheriting taggregate.

* **If the taggregate publishes it,** nest it in the root: `IUserTevent.IImported`.
* **If it roots the tevents of a taggregate that inherits the user,** declare that taggregate in its assembly, as on the
  [taggregate inheritance](taggregate-inheritance.md) page.
* **If something else publishes it,** root it in a tevent hierarchy of its own.
