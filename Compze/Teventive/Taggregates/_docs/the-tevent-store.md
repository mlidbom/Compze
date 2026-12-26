# The tevent store

The tevent store is a [taggregate store](taggregate-stores.md) that stores every tevent a taggregate has published, the
taggregate's *history*, in a SQL database, and builds the taggregate by applying its history again. It stores what
happened, not only what is: `ITeventStoreReader` reads a taggregate's history, and the taggregate as it was at any
version. This page composes it for the `User` of [Taggregate stores](taggregate-stores.md).

## What it requires of a taggregate

- **Tevents with an identity of their own.** It stores each tevent by its `Id`, which `ITaggregateTeventWithIdentity`
  declares, and which `TaggregateTeventWithIdentity` gives each tevent as it is created. A class whose tevents don't have
  one can't be declared for the tevent store: it doesn't compile.
- **A function that builds an empty instance,** declared where the store is composed, passed the container's
  `TaggregateDependencies`: `dependencies => new User(dependencies)`. The store builds each instance through it, the
  ones it applies a history to and the ones a unit of work creates.
- **Mapped types,** as [Composing it](#composing-it) shows.

## What it requires of tevent classes

The store writes each tevent as JSON, and reads it back when it applies a history whose tevents its cache doesn't hold,
as after a restart.

- **Each public property with a getter is written,** and restored as it was: through its setter, of any accessibility,
  or, for a get-only auto-property such as `public string Email { get; } = email`, through the field that holds its
  value. Properties that aren't public aren't written. The ids, the version and the time that `TaggregateTevent` and
  `TaggregateTeventWithIdentity` declare have columns of their own.
- **A constructor the store can call:** a parameterless one, of any accessibility, or else the class's one public
  constructor. That constructor's parameters are given the values of the properties of the same names, ignoring case,
  so name each after the property it sets. A parameter that matches no property is given null: one that the
  constructor only passes on to its base class, such as `userId` in the user's
  [`Registered`](taggregate-stores.md#a-taggregate-both-stores-can-persist) tevent, does no harm, since the store
  restores the ids itself.
- **A property whose type is an interface or a base class** is stored with the type of the value it holds, by its type identity,
  so that type is mapped too. Except for a collection that the interface reads back as a collection of its own type
  without one: a `List<T>`, `HashSet<T>` or `Dictionary<TKey, TValue>` behind the BCL's collection interface of the
  same kind, such as `IReadOnlyList<T>`, or the list a collection expression, such as `[]` or `[a, b]`, makes for the
  list interface it is declared as. It is written as it is, and its item types need no mapping. Any other collection
  is stored with its type, an array included.

## Composing it

[!code-csharp[](taggregate-stores.cs#composing-the-tevent-store)]

- **The domain database** holds the histories. Here the application reads the connection string from
  `USERS_CONNECTION_STRING` and passes it to `PgSqlDomainDatabase("Users", connectionString)`.
  `PgSqlTeventStoreSqlLayer()` registers the tevent store's SQL layer for PostgreSQL.
  Compze.Teventive.TeventStore.MicrosoftSql and .MySql have the layers for SQL Server and MySQL.
  [Endpoints](~/docs/tessaging/endpoints.md#the-environment) says more of the domain database.
- **The type-id interner** stores each type identity once, in the domain database's tables, and the rows refer to it by a
  number. The SQL layer registers it.
- **Its types are mapped.** The store persists each tevent's type by an identity that survives renaming and moving the type,
  as [Endpoints](~/docs/tessaging/endpoints.md#type-identities) explains for tessages.
  `RequireMappedTypesFromAssemblyContaining<User>()` declares that the types of the user's assembly are mapped, and the
  assembly maps them, in the class it declares with `[assembly: AssemblyTypeMapper(typeof(UserTypeMappings))]`:

[!code-csharp[](taggregate-stores.cs#type-mappings)]

  The mapped types are every interface and class of the taggregate's tevent hierarchy, and the class of its wrapper
  tevent, as an open generic type. A store that persists a class with a type unmapped fails at its first use,
  naming the type. `User` itself is mapped for the
  [memory image state store with its storage in tables](the-memory-image-state-store.md#stored-in-tables), which stores each row's class
  by its type identity.
- **`TeventStore` declares the classes the store persists,** each by the function that builds empty instances of it:
  `store => store.Taggregate(dependencies => new User(dependencies))`.
  A class whose instances need services of the container is declared by a registration instead, which takes the
  `TaggregateDependencies` as any other service: `store.Taggregate(TrackedTransient.For<User>().CreatedBy((TaggregateDependencies
  dependencies, Dictionary dictionary) => new User(dependencies, dictionary)))`. The registration is a
  `TrackedTransient`, the services it takes are singletons, and the class isn't disposable.
- **The LocalTessagingEngine** delivers the users' tevents to the handlers `UserHandlers.Declare` declares: see
  [Where the tevents go](taggregate-stores.md#where-the-tevents-go).

A user's `Version`, in the tevent store, counts the tevents of its history.

## A taggregate that reads another

A taggregate can read another one, such as an invoice its customer. Its class is declared by a registration that takes the
`ITaggregateStoreReader`. The taggregate gets an `ITaggregateReference` to the other one from the reader's `GetReference`,
holds the reference, not an instance, and reads the reference's `Current` each time it needs the other taggregate.

The store builds a taggregate from its history each time it is read, which determines what reading another one means:

- **An applier sees the other taggregate as it is now,** not as it was when the tevent was published, since the applier
  runs again each time the store builds the taggregate.
- **Invariants are asserted each time the store builds the taggregate,** against the other taggregate as it is now. So a
  later change to the other one can make this one fail to load, for every reader and for update, until the other one, or
  the invariant, is changed. And if the invariants of two taggregates each read the other, building either builds the
  other, without end, and the process ends with a stack overflow.
- **Each read of `Current` queries the database and applies the other taggregate's whole history,** unless the unit of
  work holds that taggregate.

