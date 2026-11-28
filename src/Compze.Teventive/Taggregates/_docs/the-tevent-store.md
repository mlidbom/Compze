# The tevent store

The tevent store is a [taggregate store](taggregate-stores.md) that keeps every tevent a taggregate has published, the
taggregate's *history*, in a SQL database, and builds the taggregate by applying its history again. It keeps what
happened, not only what is: `ITeventStoreReader` reads a taggregate's history, and the taggregate as it was at any
version. This page composes it for the `User` of [Taggregate stores](taggregate-stores.md).

## What it asks of a taggregate

- **Tevents with an identity of their own.** It keeps each tevent by its `Id`, which `ITaggregateTeventWithIdentity`
  declares, and which `TaggregateTeventWithIdentity` gives each tevent as it is created. A class whose tevents don't have
  one can't be declared for the tevent store: it doesn't compile.
- **A parameterless constructor, public or not.** It builds each instance through it, and then applies the history.
- **Mapped types,** as the next section shows.

## Composing it

[!code-csharp[](taggregate-stores.cs#composing-the-tevent-store)]

- **The domain database** holds the histories: here a SQLite database named `Users`, beside the tevent store's SQL layer
  for SQLite, `SqliteTeventStoreSqlLayer()`. Compze.Teventive.TeventStore.MicrosoftSql, .PostgreSql and .MySql have the
  layers for the other databases. [Endpoints](~/Compze/Tessaging/_docs/endpoints.md#the-environment) says more of the
  domain database.
- **The type-id interner** stores each type identity once, and the rows refer to it by a number. On SQLite it has a
  database of its own: `SqliteTypeIdInterner(new SqliteDomainDatabase("Users"))` names it `Users.TypeIdInterner`.
- **Databases are reached by name,** through the connection strings that the container's
  `IConfigurationParameterProvider` gives. `SqliteFilesIn` gives each name a file of its own in a data directory:

[!code-csharp[](taggregate-stores.cs#sqlite-files)]

- **`NewtonsoftTeventStoreSerializer()`** serializes the tevents the store writes.
- **Its types are mapped.** The store keeps each tevent's type by an identity that survives renaming and moving the type,
  as [Endpoints](~/Compze/Tessaging/_docs/endpoints.md#type-identities) explains for tessages.
  `RequireMappedTypesFromAssemblyContaining<User>()` declares that the types of the user's assembly are mapped, and the
  assembly maps them, in the class it declares with `[assembly: AssemblyTypeMapper(typeof(UserTypeMappings))]`:

[!code-csharp[](taggregate-stores.cs#type-mappings)]

  The mapped types are the taggregate's class, every interface and class of its tevent hierarchy, and the class of its
  wrapper tevent, as an open generic type. A store that keeps a class with a type unmapped fails at its first use,
  naming the type.
- **`TeventStore` declares the classes the store keeps:** `store => store.Taggregate<User>()`.
- **The LocalTessagingEngine** delivers the users' tevents to the handlers `UserHandlers.Declare` declares: see
  [Where the tevents go](taggregate-stores.md#where-the-tevents-go).

A user's `Version`, in the tevent store, counts the tevents of its history.

