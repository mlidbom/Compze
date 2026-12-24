# Serialized data versions

Compze's stores persist the values of your types as JSON, which Compze's serializer writes: a
[taggregate](~/docs/concepts.md#taggregate)'s snapshot or its tevents, the tessages waiting in an endpoint's inbox and
outbox, a document. That JSON is your application's *serialized data*. The serializer reads it strictly: a stored member
that the type no longer has fails to read, with a message that names the member, so that no value is lost without a
word. Renaming or removing a member of a stored type would then leave everything stored before the change unreadable.

A *serialized data version* lets you make such a change. It is a number that an assembly declares, and raises with each
change to how its types are serialized that what was stored before doesn't match. Each change is declared where it is
made, with the version it was made in. A *migration* of the [domain database](~/docs/concepts.md#domain-database) then
rewrites what is stored there as the types are now: see [Migrating a domain database](migrating-a-domain-database.md).

The declarations are in the package Compze.SerializedData.

## The assembly's version

[!code-csharp[](serialized-data-versions.cs#version)]

An assembly that declares no version is at version 0, and so is everything that was stored before it declared one. Raise
the version each time you change how the assembly's types are serialized in a way that what was stored before doesn't
match, and declare the change at the new version. The assembly on this page renamed members in version 1, and removed
one in version 2.

## A renamed member

[!code-csharp[](serialized-data-versions.cs#renamed)]

`[RenamedFrom("WhyRefused", version: 1)]` says that `RefusalReason` was stored as `WhyRefused` before version 1. A
migration reads it by that name in what was stored before version 1, and rewrites it with the name it has now.

- **On a property or a field.** On a positional record's parameter, the declaration targets the property:
  `[property: RenamedFrom("Offer", version: 1)] Guid MessageId`.
- **On an interface's property,** it applies to that property in every class that implements the interface: a renamed
  property of a tevent interface is declared once, on the interface.
- **A member renamed more than once** has a declaration for each rename: `[RenamedFrom("Kept", version: 1)]` and
  `[RenamedFrom("Approved", version: 2)]` on `Accepted` would say that it was stored as `Kept` before version 1, and as
  `Approved` at version 1.
- **For your own types.** A member that maps another program's format, which doesn't change with your code, uses
  System.Text.Json's `[JsonPropertyName]`, which applies at every version.

## A removed member

[!code-csharp[](serialized-data-versions.cs#removed)]

`[RemovedMember("Discount", version: 2)]`, on the type, says that its values were stored with a member `Discount` before
version 2. A migration skips that member in what was stored before version 2, and rewrites the values without it. A type
also skips the members that its base types declare removed.

## While the application runs

The declarations change nothing while the application runs: it stores and reads every value as its type is now. Only a
migration reads by them. So an application uses a domain database only once everything stored there is at its build's
versions. [Migrating a domain database](migrating-a-domain-database.md) says how a database records its versions, and
when a container rejects it.

## Types stored in JSON files

The declarations are for what a domain database stores: only a migration of a domain database reads them. A memory image
state store with its storage in JSON files has nothing in a domain database, and no migration rewrites its
files. So the types of the snapshots it persists retain a renamed member's stored name with System.Text.Json's
`[JsonPropertyName("WhyRefused")]` on its property, and name a member removed on purpose on its type with Compze's
`[RemovedMembers("Discount")]`. Both hold at every version.

A `[RenamedFrom]` or a `[RemovedMember]` on such a type loses nothing without a word: the store's strict read rejects the
first file that holds the member as it was stored, saying which member the type doesn't have.

## Deleting the declarations

Once every database the application uses has been migrated to a version, nothing stored is at an earlier one, and the
declarations of the changes made up to that version are no longer needed. Raise the assembly's
`MinimumSupportedVersion` to that version, and delete them:

```csharp
[assembly: SerializedDataVersion(2, MinimumSupportedVersion = 2)]
```

With every database at version 2, the assembly on this page deletes all of its declarations. A migration rejects a
database at an earlier version than the `MinimumSupportedVersion`, saying which version the database is at: an earlier
build, which still has the declarations, migrates it first.

## A declaration that is wrong

A container rejects an invalid declaration as it first serializes the type, with a message that says what to correct, so
that the mistake fails your application's tests and not a migration:

- **A declaration whose version is below 1,** or above the version its assembly declares.
- **A declaration in an assembly that declares no version.**
- **Declarations that would give two members of a type one name** at a version from the assembly's
  `MinimumSupportedVersion` to the version it declares.
- **A declaration in an assembly missing from the container's type map.** A domain database records versions only
  for assemblies in `ITypeMap.Assemblies`. Include the assembly with
  `TypeMappingRegistrar.RequireMappedTypesFromAssemblyContaining<T>()`, using any type in it as `T`.
  The assembly needs a [type mapper](~/docs/type-ids.md#the-type-mapper) for this call. Its mapper can be empty
  if none of its types need a type id.

## Serialization samples

Compze.Serialization.Testing's *serialization samples* are files, checked in with your code, of the JSON that Compze's
stores wrote of your types, which your specifications read back with every later build. Each store has a testing package that
adds its samples, such as Compze.Tessaging.Testing. Each sample records the serialized data versions it was stored at, and is read at them, as a migration reads what was stored at those versions:

- **While the declarations are in the code,** the samples stored before the changes still pass. The check stores a sample
  of the type as it is now beside them: commit it with the change.
- **In the change that raises `MinimumSupportedVersion` and deletes the declarations,** each sample stored at an earlier
  version fails the check, with a message that says to delete it. The declarations and the samples stored before them
  leave together.
