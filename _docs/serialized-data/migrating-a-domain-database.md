# Migrating a domain database

An assembly's [serialized data version](serialized-data-versions.md) is a number that it declares, and raises with each
change to how its types are serialized that what was stored before doesn't match, such as a renamed member, which is
declared with the version it was made in. A *migration* rewrites everything that Compze's stores have stored in a
[domain database](~/docs/concepts.md#domain-database) as the types are now, at the versions the application's build
declares, and records those versions in the database. The application runs it from a program of its own: its
*migration program*.

## The versions a database is at

A domain database records the version of each assembly in its containers' type maps that declares one. This includes
an assembly whose type mapper maps no types.

1. **The database has no version of the assembly, and nothing is stored in it:** the build's version is recorded as the
   application first uses the database. A new database is at the build's versions.
2. **The database has no version of the assembly, but has stored data.** The migration reads the assembly's data
   as version 0. Check that assumption before migrating.
3. **The database has a version of the assembly:** the build must declare exactly that version, even when nothing is
   stored.

A database can also have versions of assemblies that a container doesn't map, such as those of the other endpoints that
share it. An application's containers use such a database, but a migration rejects it: see
[When an assembly is renamed or removed](#when-an-assembly-is-renamed-or-removed).

A container rejects a database that isn't at its build's versions, as it first uses it:

- **Behind the build:**

  > The domain database's serialized data is not at the versions that this build declares. The database is at earlier
  > versions than the build: Orders.Domain is at 1 in the database and at 2 in the build. Run the application's
  > migration of the database first, with the application stopped and a backup of the database taken.

- **Ahead of it:** a later build has migrated the database. Run that build, or restore a backup taken before its
  migration.
- **Marked as being migrated,** after a migration that failed: see [When a migration fails](#when-a-migration-fails).

**Run the migration program at every deploy, the first included.** On a database that is at the build's versions,
the migration does nothing.

## Before migrating data with no recorded version

An assembly can declare a serialized data version even when its mapper maps no types. For example, its values may
only occur as members of other types. Earlier builds could store those values without recording the assembly's version.

**Reading newer data as version 0 can silently change values.** If the database has no recorded version for such an
assembly, verify which version the stored values use. When the data is newer than version 0, record its actual source
version in the database before running the migration. If you cannot establish the version, stop before migrating.

## The migration program

[!code-csharp[](migrating-a-domain-database.cs#migration-program)]

Its container declares:

- **The domain database,** as the application's other containers declare it: here the PostgreSQL database `Orders`.
- **The SQL layer of each store that the application stores data in:** here the inboxes and outboxes of endpoints, a
  memory image state store and a tevent store. A document db's is `PgSqlDocumentDbSqlLayer()`, in
  Compze.DocumentDb.PostgreSql. Compze's packages for SQL Server and MySQL have the same, starting with `MsSql` and
  `MySql`. The migration leaves a store that its container doesn't declare as it was, and what that store has stored
  then fails to read.
- **The assemblies that the application's containers declare to their type maps,** including those whose mappers
  map no types but whose versions the database records. Use `TypeMappingRegistrar.RequireMappedTypesFromAssemblyContaining<T>()`
  for each assembly with a [type mapper](~/docs/type-ids.md#the-type-mapper). Endpoints that share a domain database
  may each store types that the others don't map. The migration program maps them all.

It declares no endpoint and no store: Tessaging's SQL layer migrates the inboxes and outboxes of every endpoint of the
database, and each store's SQL layer every row of the store's tables.

The program resolves `ISerializedDataMigrator` and runs it before anything else uses the database through its container:
a container that used the database first would have rejected it, for as long as the container lives. `MigrateAsync`
returns what it did: the versions it migrated the database from and to, and how many values it rewrote. It begins
database transactions of its own, and throws when called inside one of its caller's.

**To know beforehand whether a database needs a migration,** such as before stopping the application, compare the
migrator's `GetDatabaseVersionsAsync()` with `SerializedDataVersions.FromAssemblies(typeMap.Assemblies)`, the versions
that the build declares, `typeMap` being the container's `ITypeMap`. The database needs none when they are equal.

## Running it

At every deploy of the application, the first included:

1. **Stop the application:** every endpoint, and every other program that uses the database.
2. **Take a backup of the database.**
3. **Check any [data with no recorded version](#before-migrating-data-with-no-recorded-version).**
4. **Correct the record of each [assembly that the build renamed or removed](#when-an-assembly-is-renamed-or-removed).**
5. **Run the new build's migration program.**
6. **Start the new build.**

## When an assembly is renamed or removed

The database records each assembly's version by the assembly's name. When a build no longer has an assembly by that name,
its deploy corrects the record, in the table `SerializedDataVersion`, before the migration program runs:

- **A renamed assembly:** rename its record.

  ```sql
  UPDATE SerializedDataVersion SET AssemblyName = 'Orders.Sales' WHERE AssemblyName = 'Orders.Domain'
  ```

- **A removed assembly:** once nothing of its types is stored any more, remove its record.

  ```sql
  DELETE FROM SerializedDataVersion WHERE AssemblyName = 'Orders.Discounts'
  ```

`MigrateAsync` and `GetDatabaseVersionsAsync` reject a database that records an assembly that their container doesn't map,
and change nothing. The message names the assembly, and gives these statements for it. Before running one, make sure that
the assembly isn't missing for another reason:

- **The migration program doesn't map it by mistake.** Map it there, as the application's containers do.
- **A later build has used the database,** and only that build has the assembly. Run that build, or restore a backup taken
  before its migration.

## What a migration rejects

Before it rewrites anything, a migration rejects, with a message that says what to correct:

- **A database that records an assembly that its container doesn't map:** see
  [When an assembly is renamed or removed](#when-an-assembly-is-renamed-or-removed).
- **A database ahead of the build,** or at an earlier version of an assembly than the build's `MinimumSupportedVersion`
  of it: see [Deleting the declarations](serialized-data-versions.md#deleting-the-declarations).
- **A store in use:** an endpoint that still runs, or a memory image that holds its store's tables. A migration takes the
  locks that the stores' users take.
- **A stored value of a type that its container doesn't map.** One rejection lists every such type of every store, by the
  name the database last knew it by. For an outbox whose tessages of such a type have all been delivered, it says that
  they may be deleted instead.

## What a migration does

1. **It marks the database as being migrated.** No container uses a marked database.
2. **It rewrites every stored value, in batches,** each in a database transaction of its own, so that a database of any
   size can be migrated: each taggregate's snapshot in a memory image state store, each tevent in a tevent store, each
   tessage in the endpoints' inboxes and outboxes, scheduled tevents included, and each document in a document db. It
   reads each value as the declarations say it was stored at the database's versions, and writes it as its type is now.
3. **It verifies every value it rewrote:** it reads the rewritten value, serializes it again, and compares the result
   with what was stored, member by member. A member whose value was lost fails the migration, with a message that names
   the member and the value.
4. **It records the build's versions** in place of the mark.

It changes rows only, never the shape of a table. A memory image state store that stores its taggregates in JSON files
has nothing in the domain database, and no migration rewrites its files: see
[Types stored in JSON files](serialized-data-versions.md#types-stored-in-json-files).

### The tevents a tevent migration replaced

A tevent store can also change taggregates' histories, with *tevent migrations*: each an `ITeventMigration`, which
replaces or removes tevents as the store reads them. Once the store has persisted its tevent migrations, with
`ITeventStore.PersistMigrations()`, no read of the store returns the tevents they replaced or removed. A migration leaves
those tevents as they were stored: an application persists its tevent migrations so that it can delete those tevents'
types.

## When a migration fails

A migration that fails, such as one that found a value whose rewrite lost a member's value, leaves the database partly
migrated, and marked. Every container rejects a marked database, the migration program's included:

> The domain database is marked as being migrated, by process 4711 (Orders.Migration) on ORDERS-HOST, since 2026-12-20
> 10:15:00 +01:00: that migration of its serialized data did not complete, and left the database partly migrated.
> Restore the backup taken before the migration, correct what the migration's failure said, and run the migration again.

So: restore the backup, correct what the failure said, and run the migration again.

## Endpoints that exchange a type are migrated together

Compze doesn't translate between endpoints on builds that declare different versions: each writes what it sends as the
types are in its own build. So endpoints that exchange a type are deployed, and their databases migrated, together.
Between endpoints on different builds, a renamed member's value doesn't arrive: the receiver of a tommand fails to read
it, and a tevent's subscriber, or a Typermedia client reading a result, skips the members it doesn't know, and loses the
value without a word.
