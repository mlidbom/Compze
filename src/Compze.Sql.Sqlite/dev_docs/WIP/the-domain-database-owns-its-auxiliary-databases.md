# The SQLite domain database owns its auxiliary databases

Status: a design for Magnus to decide on. Nothing has been built yet. Written 2026-11-29 on the branch
`sqlite-domain-database-owns-its-files`, from `origin/main` at aa77e90fe.

## In short

- **A consumer declares a SQLite domain database once, by its file or by a connection string name.** The type-id
  interner's database and the peer registry's database are derived from it: they sit beside its file, or take names
  derived from its name. No consumer writes an `IConfigurationParameterProvider` to use a file.
- **Every SQLite component gets the declared domain database from the container and asks it where its own database is.**
  No component takes a name or a `SqliteDomainDatabase` argument. Each SQL layer registers the type-id interner it needs,
  as the server engines' layers already do.
- **The value is internal.** It knows where the database is and derives the auxiliary databases, but no public member
  takes it, so a public type would only be a second way to say what the two declarations already say. **This departs
  from what Magnus was told.** See [Why the value is internal](#why-the-value-is-internal).
- **`SqliteMemoryDomainDatabase` is removed.** In a testing container it registers exactly what
  `SqliteDomainDatabase(name)` registers, and in production it throws. See
  [In memory: the DbPool's pooled SQLite](#in-memory-the-dbpools-pooled-sqlite).
- **The server engines have no auxiliary databases,** so they keep their model. What they share with SQLite after this
  change is the shape of a composition. See [The server engines](#the-server-engines).
- **No consumer outside Compze uses any SQLite package.** JAStudio, Deskmancer and the tooling were checked; nothing to
  migrate there.

Names for Magnus to review are marked **[review-naming]**.

## The proposed public API

```csharp
// Compze.Sql.Sqlite.Wiring
public static class SqliteDomainDatabaseRegistrar
{
   ///<summary>Declares the domain database this container joins: the SQLite database in databaseFile, and its auxiliary
   /// databases beside it, such as Accounts.TypeIdInterner.sqlite beside Accounts.sqlite.</summary>
   public static IComponentRegistrar SqliteDomainDatabase(this IComponentRegistrar registrar, FileInfo databaseFile);       //kept: now it owns its auxiliary databases

   ///<summary>Declares the domain database this container joins: the SQLite database whose connection string the container's
   /// IConfigurationParameterProvider gives for connectionStringName, and its auxiliary databases by the names derived from
   /// it, such as Accounts.TypeIdInterner.</summary>
   public static IComponentRegistrar SqliteDomainDatabase(this IComponentRegistrar registrar, string connectionStringName); //kept
}

// Compze.Tessaging.Sqlite.Wiring
public static class SqliteTessagingRegistrar
{
   extension(ExactlyOnceEndpointBuilder @this)
   {
      public ExactlyOnceEndpointBuilder SqliteDomainDatabase(FileInfo databaseFile);       //new [review-naming]
      public ExactlyOnceEndpointBuilder SqliteDomainDatabase(string connectionStringName); //kept
   }

   public static IComponentRegistrar SqliteTessagingSqlLayer(this IComponentRegistrar registrar);  //loses its SqliteDomainDatabase parameter [review-naming]
}

// Compze.TypeIdentifiers.Interning.Sqlite.Wiring
public static class SqliteTypeIdInternerRegistrar
{
   ///<summary>Registers the type-id interner of the SQLite domain database this container declares, in its auxiliary
   /// database TypeIdInterner, unless an interner is registered already. Each SQLite SQL layer that needs it calls this.</summary>
   public static IComponentRegistrar SqliteTypeIdInterner(this IComponentRegistrar registrar);   //replaces both overloads [review-naming]
}

// The signatures stay the same; the first two now register the type-id interner they use:
registrar.SqliteDocumentDbSqlLayer();
registrar.SqliteTeventStoreSqlLayer();
registrar.SqliteMemoryImageStateStoreSqlLayer();   //uses no interner: unchanged
```

**Removed:** the public class `SqliteDomainDatabase`, `SqliteTypeIdInterner(SqliteDomainDatabase)`,
`SqliteTypeIdInterner(string)`, and `SqliteMemoryDomainDatabase(string)` with its class
`SqliteMemoryDomainDatabaseRegistrar`.

**Files on disk [review-naming]:** a domain database in `Accounts.sqlite` keeps its auxiliary databases in
`Accounts.PeerRegistry.sqlite` and `Accounts.TypeIdInterner.sqlite` beside it. The auxiliary database's name goes before
the extension, whatever the extension is: `Accounts.db` gives `Accounts.TypeIdInterner.db`, and `Accounts` gives
`Accounts.TypeIdInterner`. They use the same names as the connection string names derived today, so there is one
convention.

### What a consumer writes

The tevent store, in `src/Compze.Teventive/Taggregates/_docs/taggregate-stores.cs` (region `composing-the-tevent-store`).
Today it is eight calls plus a class the consumer writes:

```csharp
containerBuilder.Registrar
                .Register(Singleton.For<IConfigurationParameterProvider>().CreatedBy(() => new SqliteFilesIn(dataDirectory)))
                .SqliteDomainDatabase("Users")
                .SqliteTypeIdInterner(new SqliteDomainDatabase("Users"))
                .SqliteTeventStoreSqlLayer()
                .NewtonsoftTeventStoreSerializer()
                .RequireMappedTypesFromAssemblyContaining<User>()
                .TeventStore(store => store.Taggregate<User>())
                .LocalTessagingEngine(UserHandlers.Declare);
//...and the region sqlite-files: class SqliteFilesIn : IConfigurationParameterProvider { ... }
```

After the change it is six calls, and the region `sqlite-files` and its class are gone:

```csharp
containerBuilder.Registrar
                .SqliteDomainDatabase(new FileInfo(Path.Combine(dataDirectory.FullName, "Users.sqlite")))
                .SqliteTeventStoreSqlLayer()
                .NewtonsoftTeventStoreSerializer()
                .RequireMappedTypesFromAssemblyContaining<User>()
                .TeventStore(store => store.Taggregate<User>())
                .LocalTessagingEngine(UserHandlers.Declare);
```

An exactly-once endpoint's environment, in `src/Compze.Tessaging/_docs/endpoints.cs` (region `environment`). Today:

```csharp
public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
{
   endpointBuilder.Registrar.Register(Singleton.For<IConfigurationParameterProvider>()
                                               .CreatedBy(() => new SqliteFilesIn(_dataDirectory)));
   endpointBuilder.SqliteDomainDatabase("Accounts");   //takes three connection strings: Accounts, Accounts.PeerRegistry, Accounts.TypeIdInterner
}
//...plus the class SqliteFilesIn
```

After the change:

```csharp
public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
   endpointBuilder.SqliteDomainDatabase(new FileInfo(Path.Combine(_dataDirectory.FullName, "Accounts.sqlite")));
```

## The public API: the three ways to locate a database

### By file

`SqliteDomainDatabase(FileInfo)` exists today, but only for compositions with no auxiliary database: it registers the
domain database's pool from the file, while the interner and the peer registry still need names that configuration
resolves. A tevent store, a document database or an exactly-once endpoint on a file therefore needs an
`IConfigurationParameterProvider` all the same. That is the problem website-and-docs ran into.

After the change, the file is the whole declaration. The file and its auxiliary databases beside it are used as they are
in a testing container too, without the test database pool, as the overload's remarks already say of the file itself.
A consumer's specification that gives each scenario a folder of its own needs no pool.

### By connection string name

`SqliteDomainDatabase(string connectionStringName)` stays, for consumers who keep connection strings in configuration,
and for the testing hosts, which reserve databases by name in the test database pool. The domain database takes the
connection string the container's `IConfigurationParameterProvider` gives for the name, and each auxiliary database takes
the one for its derived name, `«name».PeerRegistry` and `«name».TypeIdInterner`. Those are the same three names as
today. So configuration still gives three connection strings, and the docs say so on the page for this overload.

**Deriving the auxiliary databases' connection strings from the domain database's own connection string, so that
configuration needs only one, doesn't work with the test database pool.** The pool resets and deletes only the databases
it reserved. A file derived beside a pooled database would keep its data into the next test that reserves that database.
An in-memory database derived beside a pooled one would have no connection keeping it alive, so it would vanish between
uses.

### In memory: the DbPool's pooled SQLite

- **In-memory is not a kind of domain database a consumer declares.** It is one of the two ways the test database pool
  backs a named database. In a testing container, a named domain database takes its connection string and each auxiliary
  database's from `DbPool.ConnectionStringFor`, by the derived names, as today. Whether the pooled databases are files
  in the temp folder or shared-cache in-memory databases kept alive by the pool is decided by the pool's SQL layer, which
  the test's combination picks (`SqlLayer.Sqlite` or `SqlLayer.SqliteMemory`, in
  `TestingComponentRegistrarDbPool.CurrentTestsDbPoolIfNotCloneContainer`).
- **`SqliteMemoryDomainDatabase(name)` therefore declares nothing of its own.** In a testing container,
  `SqliteMemoryDbPoolRegistrar.Register` and `SqliteSqlDbPoolRegistrar.Register` have the same body, so both registrations
  are identical. In production it throws "composable only under the testing hosts". Removing it removes a public
  declaration whose name claims something it doesn't decide.
- **In-memory storage in production stays an open question,** the one the `todo:review` in
  `SqliteMemoryConnectionPoolRegistrar` asks. If Magnus wants it, it becomes a third way to locate the internal value,
  with a connection kept open for each of its databases, the domain database and each auxiliary one, plus a public
  declaration at that time.

### Why the value is internal

- **No public member would take it.** One container has one domain database: its single `ISqliteConnectionPool`. So an
  argument on each SQL layer could only ever be passed the same value or a wrong one. The layers find the value in the
  container instead, as they already find the pool.
- **What stays public is the declaration, by file or by name.** A public value would add factories and a declaration
  that takes it: `endpointBuilder.SqliteDomainDatabase(SqliteDomainDatabase.InFile(file))`. That is more to read and one
  more public type to maintain, and a consumer could do nothing with it that the two overloads don't already allow.
- **Adding a public member later is cheap; taking one back is not.** If a public member ever needs the value, such as a
  third way to locate a database or something a consumer does with a whole database, like listing its files, the value
  can be made public then.
- **What this costs:** a connection string name is passed as a bare string, as on the server engines
  (`MsSqlDomainDatabase(string connectionStringName)`). The parameter's name says what the string is; no type does.

## What every SQLite component takes

**The components that take a name today,** found by searching for every registration of an SQLite connection pool and
every use of `SqliteDomainDatabase.ConnectionStringName`:

1. `registrar.SqliteDomainDatabase(string)`, through the internal `SqliteConnectionPool(string)`.
2. `registrar.SqliteMemoryDomainDatabase(string)`, through the internal `SqliteMemoryConnectionPool(string)`. This one was
   missing from the brief's list.
3. The public class `SqliteDomainDatabase(string connectionStringName)`.
4. `SqliteTypeIdInterner(SqliteDomainDatabase)`, which builds `"«name».TypeIdInterner"`, and `SqliteTypeIdInterner(string)`,
   both through the internal `SqliteTypeIdInternerConnectionPool(string)`.
5. `SqliteTessagingSqlLayer(SqliteDomainDatabase)`, which builds `"«name».PeerRegistry"`, through the internal
   `SqliteAuxiliaryDatabaseConnectionPool<ISqlitePeerRegistryConnectionPool>(string, …)`.
6. `ExactlyOnceEndpointBuilder.SqliteDomainDatabase(string)`.
7. The four SQLite testing registrars in `Compze.Hosting.Testing`'s `TestingComponentRegistrar`: domain, memory,
   interner and auxiliary, each `Register(string connectionStringName …)`.

**The copies of the naming convention:** `SqliteTypeIdInternerRegistrar` ("TypeIdInterner"), `SqliteTessagingRegistrar`
("PeerRegistry"), `Compze.Tessaging.Hosting.Testing`'s `TestingComponentRegistrar.SqlLayer.cs` ("TypeIdInterner", in two
branches), the consumer-proof specification
`Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions` (twice),
and DevScripts' `WatchDbPool.cs`, which labels the pool's reservations by the two suffixes. The last copy stays valid,
since named databases keep their names.

**Each component, today and after:**

| Component | Takes today | Takes after the change |
|---|---|---|
| The domain database's pool, `ISqliteConnectionPool` | a name, a file, or an in-memory name, each by a registration path of its own | the container's domain database: its connection string |
| The interner's pool, `ISqliteTypeIdInternerConnectionPool` | a name, built by the caller or given by the consumer | the container's domain database: its auxiliary database `TypeIdInterner` |
| The peer registry's pool, `ISqlitePeerRegistryConnectionPool` | a name, built from the `SqliteDomainDatabase` passed to `SqliteTessagingSqlLayer` | the container's domain database: its auxiliary database `PeerRegistry` |
| `SqliteDatabaseProcessLocks` | the domain pool, whose connection string gives the folder for its lock files | unchanged |
| The domain database's `SqliteSqlLayerSchemaManager` | the domain pool | unchanged |
| Tessaging's inbox, outbox and endpoint catalog SQL layers | the domain pool and the interner | unchanged |
| The tevent store's and the document database's SQL layers | the domain pool and an interner the consumer had to register | unchanged, but their registrations now register the interner |
| The memory image state store's SQL layer | the domain pool and the process locks | unchanged |
| SQLite's testing registrars | four, each turning a name into a pooled database | one: a named domain database's connection strings come from the DbPool |

Each package that owns an auxiliary database names it once, beside its pool type: `"PeerRegistry"` in
`Compze.Tessaging.Sqlite`, and `"TypeIdInterner"` in `Compze.TypeIdentifiers.Interning.Sqlite`. The rule that turns such
a name into a location lives once, on the value.

## The server engines

**They have no auxiliary databases.** Checked in `MsSqlTessagingRegistrar` and `MsSqlTypeIdInternerRegistrar`, and in
their MySQL and PostgreSQL counterparts: the interner's tables, the peer registry's tables and the process locks' holder
table all live in the domain database, behind the domain pool. They commit outside the unit of work's transaction on a
second connection with the ambient transaction suppressed: `TransactionScopeOption.Suppress` in
`MsSqlTypeIdInternerPersistence`, and `TransactionScopeCe.SuppressAmbientAsync` in `DurablePeerRegistry`. A server locks
rows and pages, not the whole database, so that second writer doesn't wait for the domain transaction. SQLite allows one
writer per database, behind Compze's in-process write gate, which is why its auxiliary databases exist.

**So the value isn't worth having for them.** A server domain database's location is a connection string name, and it
has nothing to derive, so the value would be a wrapper around a string.

**The symmetry that matters is the shape of a composition, and this design delivers it.** On every engine, a composition
becomes `XDomainDatabase(...)` followed by SQL layers that take no arguments, each registering the interner it needs. The
testing hosts' SQLite branch becomes as short as the servers':

```csharp
SqlLayer.Sqlite or SqlLayer.SqliteMemory => @this.SqliteDomainDatabase(connectionStringName)
                                                 .SqliteDocumentDbSqlLayer()
                                                 .SqliteTessagingSqlLayer()
                                                 .SqliteTeventStoreSqlLayer(),
```

## Exactly-once in-order, walked through

The design changes where the peer registry's and the interner's databases are located, not what is written to them or
when. Two consequences, both by construction:

- **The auxiliary databases can no longer be paired with another domain database's data.** The interner's integers are
  "meaningful ONLY within the single database that assigned it" (`ITypeIdInterner`'s documentation), yet they are stored
  in the domain database's rows. Today, `SqliteTypeIdInterner(string)` can point a domain database at another interner
  database, whose integers then name the wrong types. In the same way, the peer registry's memory of which peers this
  endpoint has met has to belong to the outbox whose streams it governs. After the change, each auxiliary database is
  derived from its domain database, and there is no way to point it elsewhere.
- **A named declaration locates every database exactly where it does today,** so nothing about delivery changes there. A
  file declaration locates databases that couldn't be reached before without configuration.

## Migration

Greenfield, so these are listed to show what changes, not to plan any compatibility.

### What breaks for consumers

1. **The public class `SqliteDomainDatabase` is gone.** Every `new SqliteDomainDatabase("…")` stops compiling.
2. **`SqliteTypeIdInterner(SqliteDomainDatabase)` and `SqliteTypeIdInterner(string)` are gone.** The interner is
   registered by each SQL layer that needs it, from the declared domain database. No consumer needs to call the
   parameterless `SqliteTypeIdInterner()`.
3. **`SqliteTessagingSqlLayer(SqliteDomainDatabase)` becomes `SqliteTessagingSqlLayer()`.**
4. **`SqliteMemoryDomainDatabase(string)` and `SqliteMemoryDomainDatabaseRegistrar` are gone.**
5. **A file-declared domain database creates two files beside its own** once Tessaging or an interner is used:
   `«name».PeerRegistry«ext»` and `«name».TypeIdInterner«ext»`. They belong to the database: back them up, move them and
   delete them together.

What a consumer gains without breaking anything: a container with a SQLite domain database, the tevent store or the
document database, and no explicit interner now resolves, where before it failed to resolve `ITypeIdInterner`. And
`ExactlyOnceEndpointBuilder.SqliteDomainDatabase(FileInfo)` is new.

Packages whose public API changes: Compze.Sql.Sqlite, Compze.TypeIdentifiers.Interning.Sqlite and
Compze.Tessaging.Sqlite. Packages whose behavior changes with the same signatures: Compze.DocumentDb.Sqlite and
Compze.Teventive.TeventStore.Sqlite. Internal changes only: Compze.Hosting.Testing and Compze.Tessaging.Hosting.Testing.
Each gets a changelog entry in the increment that changes it.

### Call sites in Compze

- **Production code:** `src/Compze.Sql.Sqlite` (`SqliteDomainDatabase.cs`, `Wiring/SqliteDomainDatabaseRegistrar.cs`,
  `Wiring/SqliteMemoryDomainDatabaseRegistrar.cs`, and the `Wiring/_internal` pool registrars `SqliteConnectionPool…`,
  `SqliteMemoryConnectionPool…`, `SqliteTypeIdInternerConnectionPool…` and `SqliteAuxiliaryDatabaseConnectionPool…`, plus
  `_internal/ISqliteTypeIdInternerConnectionPool.cs`, which moves to Compze.TypeIdentifiers.Interning.Sqlite's
  `_private`), `src/Compze.TypeIdentifiers.Interning.Sqlite/Wiring/SqliteTypeIdInternerRegistrar.cs`,
  `src/Compze.Tessaging.Sqlite/Wiring/SqliteTessagingRegistrar.cs`,
  `src/Compze.DocumentDb.Sqlite/Wiring/SqliteDocumentDbRegistrar.cs`, and
  `src/Compze.Teventive.TeventStore.Sqlite/Wiring/SqliteTeventStoreRegistrar.cs`.
- **The testing hosts:** `src/Compze.Hosting.Testing/Wiring/TestingComponentRegistrar.cs` (four SQLite testing registrars
  become one) and `src/Compze.Tessaging.Hosting.Testing/Wiring/TestingComponentRegistrar.SqlLayer.cs`.
- **Tests:** `test/Compze.Sql.InternalSpecifications/DomainDatabaseOnTheCurrentSqlLayer.cs`,
  `test/Compze.Tests.Integration/CQRS/MemoryImageStateStore/MemoryImageStateStoreInTablesTestingRegistrar.cs`,
  `test/Compze.Tests.Integration/Hosting/Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions.cs`
  (its two SQLite branches become one), and `test/Compze.Tests.SameMachine.EndpointHostProcess/Program.cs`, which
  declares a file and loses its `SqliteDatabasePerConnectionStringNameConfigurationParameterProvider`.
  `test/Compze.Tests.Integration/Sql/Sqlite/Given_a_SQLite_domain_database_declared_by_its_file.cs` stays valid.
- **Doc comments that name the old API:** `SqliteTessagingRegistrar`, `SqliteTypeIdInternerRegistrar`,
  `SqliteDomainDatabaseRegistrar` and `ExactlyOnceEndpointBuilder`. The `refactor:` comment in
  `ExactlyOnceEndpointBuilder.SqliteDomainDatabase(string)` is resolved by this change.

### JAStudio, Deskmancer and the tooling

**None of them references any Compze SQL package.** Checked on 2026-11-29: JAStudio at 907089414, Deskmancer at
91ecf45c, `~/.claude`, and every other project under `C:\Dev`. Deskmancer's two `ConfigureDomainDatabase`
implementations (`ObservationChannelEnvironment`, `RealWindowsDriverChannel`) are empty, for best-effort endpoints, and
are untouched.

### The docs pages

- **Published:** `src/Compze.Teventive/Taggregates/_docs/taggregate-stores.cs` and `the-tevent-store.md` (the bullets on
  the interner and on "Databases are reached by name"), `src/Compze.Tessaging/_docs/endpoints.cs` and `endpoints.md` (the
  paragraph on the three databases), and `src/Compze.Teventive.MemoryImageStateStore.Sqlite/README.md`.
- **Development docs:** `src/Compze.Hosting/dev_docs/hosting.md`, `src/Compze.Hosting/dev_docs/wip/same-machine-hosting.md`,
  `src/Compze.Tessaging/dev_docs/storage.md`, `endpoint-declarations.md` and `tessaging.md`,
  `src/Compze.TypeIdentifiers.Interning/dev_docs/persisted-type-identity-design.md`,
  `dev_docs/taggregate-improvements/shared/the-memory-image-state-store-in-tables.md`, and
  `dev_docs/TODO/compze-dbpool-as-a-testing-package-for-consumers.md`.

## Increments

Each builds and passes C-Test, and is committed and pushed on its own.

1. **The declared domain database is in the container and knows where it is.** This is internal only. Every declaration
   (`SqliteDomainDatabase(string)`, `SqliteDomainDatabase(FileInfo)` and `SqliteMemoryDomainDatabase(string)`) registers
   the internal value, and the domain pool is created from it. The named declaration's testing branch becomes the one
   place where the DbPool comes in. The public API is unchanged, and the public class keeps its name for now, so the
   internal value has a temporary name.
2. **Its auxiliary databases are derived from it.** The interner's pool and the peer registry's pool are created from the
   container's value. `SqliteTypeIdInterner()` and `SqliteTessagingSqlLayer()` lose their parameters, and the SQL layers
   of the tevent store, the document database and Tessaging register the interner themselves. The public class
   `SqliteDomainDatabase` goes, and the internal value takes its name. `ISqliteTypeIdInternerConnectionPool` moves to
   Compze.TypeIdentifiers.Interning.Sqlite, and the interner's and the auxiliary database's testing registrars go. The
   docs examples keep their names and `SqliteFilesIn` for one more increment, since they compile, but lose the
   `SqliteTypeIdInterner(...)` call, and their pages lose its bullet.
3. **One file is the whole declaration.** `ExactlyOnceEndpointBuilder.SqliteDomainDatabase(FileInfo)` is added. New
   specifications: a tevent store, and an exactly-once endpoint talking to itself, on a file-declared domain database in a
   folder of its own, with no `IConfigurationParameterProvider` registered, keep their auxiliary databases beside the
   file. Both docs examples declare one file, `SqliteFilesIn` goes from both, their pages say what the file and its
   neighbours are, and the SameMachine host process declares a file.
4. **`SqliteMemoryDomainDatabase` goes,** if Magnus agrees. Its registrar, the memory pool registrar and its testing
   registrar are deleted, and the specifications declare `SqliteDomainDatabase(name)` for both SQLite combinations.
5. **The development docs are brought up to date,** and this design moves out of `WIP` as the record of what was built.

## The internals, as a sketch

The building settles the details; internal names aren't for review.

```csharp
namespace Compze.Sql.Sqlite._internal;

///<summary>The SQLite domain database a container declares: where it is, and where each of its auxiliary databases is.</summary>
abstract class SqliteDomainDatabase
{
   internal static SqliteDomainDatabase InFile(FileInfo databaseFile);
   internal static SqliteDomainDatabase ByConnectionStringName(string connectionStringName, Func<string, string> connectionStringOfTheName);

   ///<summary>The domain database's connection string, found at the first use.</summary>
   internal abstract string ConnectionString { get; }

   ///<summary>The connection string of its auxiliary database auxiliaryDatabaseName, such as "TypeIdInterner": the file beside
   /// its own, or the connection string of its name with ".TypeIdInterner" appended.</summary>
   internal abstract string ConnectionStringOfItsAuxiliaryDatabase(string auxiliaryDatabaseName);
}
```

- **The declarations register the value.** The file declaration registers an instance. The named declaration registers
  it created from `IConfigurationParameterProvider` in production, or from `DbPool.ConnectionStringFor` in a testing
  container, the one remaining SQLite testing registrar. Both then register the domain pool as
  `(SqliteDomainDatabase database) => ISqliteConnectionPool.CreateInstance(() => database.ConnectionString)`. A second
  declaration in one container fails at registration with a message that says so.
- **An auxiliary database's pool** is registered by its owning package through one internal registrar:
  `SqliteAuxiliaryDatabaseConnectionPool<TPool>(auxiliaryDatabaseName, createPool)`, created by
  `(SqliteDomainDatabase database) => createPool(() => database.ConnectionStringOfItsAuxiliaryDatabase(auxiliaryDatabaseName))`.
  It has no testing branch: that was decided where the domain database was declared.
- **Connection strings are resolved lazily,** as today. The pools take a `Func<string>`, and a pooled database is reserved
  at its first use.
- **The marker pool types stay,** `ISqlitePeerRegistryConnectionPool` and `ISqliteTypeIdInternerConnectionPool`, because
  the container keys by type. Each lives in the package that owns its auxiliary database.

## Noticed on the way, left out of this design

- **`MsSqlDocumentDbSqlLayer()` doesn't register the type-id interner it resolves,** while MySQL's and PostgreSQL's do.
  A container with an MsSql domain database and only the document database fails to resolve `ITypeIdInterner`.
- **Only SQLite has `ExactlyOnceEndpointBuilder.XDomainDatabase(...)`.** The servers' consumers write
  `ConfigurePersistence(registrar => …)`, which carries `todo:review: This just dealing in an IComponentRegistrar feels
  questionable`.
- **Every engine's `XTypeIdInterner()` is public,** but once every layer registers the interner it needs, no consumer has
  to call one. All four could be internal.
- **Every engine has a testing registrar of its own that does `dbPool.ConnectionStringFor(name)`.** A single seam in
  Compze.Sql.Common, a container's way of turning a connection string name into a connection string, could replace them
  all.
- **The READMEs of Compze.Sql.Sqlite, .MicrosoftSql, .MySql and .PostgreSql say "For Compze internal use only",** while
  each package's description, and the docs, have consumers call its `XDomainDatabase(...)`.
- **`persisted-type-identity-design.md` links `src/Compze.Sql.Sqlite/ISqliteTypeIdInternerConnectionPool.cs`**, by a
  relative path that doesn't resolve, to a file that has since moved to `_internal/`.
