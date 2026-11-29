# The SQLite domain database owns its auxiliary databases

Built 2026-11-29 on the branch `sqlite-domain-database-owns-its-files`, in five increments, from a design Magnus chose
the same day. This is the record of what was built and why; the design as Magnus approved it is this file at f8ec9a89c
(`src/Compze.Sql.Sqlite/dev_docs/WIP/`).

## In short

- **A consumer declares a SQLite domain database once, by its file or by a connection string name.** The type-id
  interner's database and the peer registry's database derive from it: files beside its file, or connection string names
  derived from its name. No consumer writes an `IConfigurationParameterProvider` to use a file.
- **Every SQLite component gets the declared domain database from the container and asks it where its own database is.**
  No component takes a name or a domain database argument. Each SQL layer registers the type-id interner it needs, as the
  server engines' layers do.
- **The domain database is an internal value.** No public member takes it, so a public type would only be a second way to
  say what the declarations already say.
- **`SqliteMemoryDomainDatabase` is gone.** In a testing container it declared what `SqliteDomainDatabase(name)`
  declares, and in production it threw.

Names for Magnus's review carry `review-naming:` comments at the code.

## The public API

```csharp
// Compze.Sql.Sqlite.Wiring.SqliteDomainDatabaseRegistrar
registrar.SqliteDomainDatabase(FileInfo databaseFile);            //its auxiliary databases are files beside it
registrar.SqliteDomainDatabase(string connectionStringName);      //they are reached through «name».PeerRegistry and «name».TypeIdInterner

// Compze.Tessaging.Sqlite.Wiring.SqliteTessagingRegistrar
endpointBuilder.SqliteDomainDatabase(FileInfo databaseFile);      //new; review-naming
endpointBuilder.SqliteDomainDatabase(string connectionStringName);
registrar.SqliteTessagingSqlLayer();                              //lost its SqliteDomainDatabase parameter; review-naming

// Compze.TypeIdentifiers.Interning.Sqlite.Wiring.SqliteTypeIdInternerRegistrar
registrar.SqliteTypeIdInterner();                                 //replaces both overloads; every layer that needs it calls it; review-naming

// The same signatures; the first two now register the interner they use:
registrar.SqliteDocumentDbSqlLayer();
registrar.SqliteTeventStoreSqlLayer();
registrar.SqliteMemoryImageStateStoreSqlLayer();
```

**Removed:** the public class `SqliteDomainDatabase`, `SqliteTypeIdInterner(SqliteDomainDatabase)`,
`SqliteTypeIdInterner(string)`, and `SqliteMemoryDomainDatabase(string)` with `SqliteMemoryDomainDatabaseRegistrar`.

**Files on disk (review-naming):** a domain database in `Accounts.sqlite` keeps its auxiliary databases in
`Accounts.PeerRegistry.sqlite` and `Accounts.TypeIdInterner.sqlite` beside it. The auxiliary database's name goes before
the extension, whatever it is. They are the same names as the derived connection string names: one convention.

## The model

- **`Compze.Sql.Sqlite._internal.SqliteDomainDatabase`** is the domain database a container declares. It knows where it
  is, in a file or reached through a connection string name, and gives the connection string of the domain database and
  of each of its auxiliary databases, by the auxiliary database's name. Connection strings are looked up at each call, so
  only at a pool's first use: the test database pool reserves its database then.
- **An auxiliary database** is a database of a Compze component's own, beside the domain database. SQLite allows one writer
  per database, and the type-id interner and the peer registry commit outside the unit of work's transaction, so on SQLite
  they can't share the domain database. They belong to it all the same, so no component is told where its auxiliary
  database is: it asks the domain database. Each owning package names its auxiliary database once, on its pool type:
  `ISqlitePeerRegistryConnectionPool.AuxiliaryDatabaseName` and `ISqliteTypeIdInternerConnectionPool.AuxiliaryDatabaseName`.
- **The declarations** (`DeclaredSqliteDomainDatabaseRegistrar`) register the value and the domain database's pool
  created from it. The file declaration registers an instance. The named declaration creates it from
  `IConfigurationParameterProvider` in production, or from `DbPool.ConnectionStringFor` in a testing container: the one
  SQLite testing registrar, where four were.
- **An auxiliary database's pool** is registered by its owning package through `SqliteAuxiliaryDatabaseConnectionPool<TPool>`,
  created from the container's domain database. It has no testing branch: that was decided where the domain database was
  declared.
- **In-memory SQLite is how the test database pool backs a named database** when the test's combination is
  `SqlLayer.SqliteMemory`. It is no kind of domain database a consumer declares.

## By construction

- **The auxiliary databases can't be paired with another domain database's data.** The interner's integers mean something
  only together with the domain database whose rows store them (`ITypeIdInterner`'s documentation), and the peer
  registry's memory of the peers met belongs to the outbox whose streams it governs. `SqliteTypeIdInterner(string)` could
  point a domain database at another interner's database; now each auxiliary database derives from its domain database.
- **A named declaration locates every database where it was located before,** so nothing about delivery changed there.

## Why the server engines keep their model

They have no auxiliary databases. Their interner, peer registry and process lock tables live in the domain database, and
commit on a second connection with the ambient transaction suppressed, which a server allows because it locks rows, not
the whole database. A value for them would wrap a connection string name with nothing to derive. What they share with
SQLite is the shape of a composition: a declaration, then SQL layers that take no arguments and register what they need.

## Departures from the design

- **A second domain database declared in one container** fails with the container's own message, "Service type
  'Compze.Sql.Sqlite._internal.SqliteDomainDatabase' is already registered", rather than a message of Compze's wording.
- **The endpoint's specification sends itself a tommand for a deferred handler,** not an ordinary one: an endpoint executes
  a tommand that its own handlers serve inline, in the sender's unit of work, so it never reaches the outbox and inbox,
  which are what intern type ids.

## Open

- **In-memory SQLite storage in production.** The `todo:review` on the removed `SqliteMemoryConnectionPoolRegistrar`
  asked whether a production composition should be able to declare it as transient storage. If so, it becomes a third
  way to locate the domain database, with a connection kept open for each of its databases, the domain database and each
  auxiliary one, and a public declaration then.

## Noticed while building, left for later

- **`MsSqlDocumentDbSqlLayer()` doesn't register the type-id interner it resolves,** while MySQL's and PostgreSQL's do.
  A container with an MsSql domain database and only the document database fails to resolve `ITypeIdInterner`.
- **Only SQLite has `ExactlyOnceEndpointBuilder.XDomainDatabase(...)`.** The servers' consumers write
  `ConfigurePersistence(registrar => …)`, which carries `todo:review: This just dealing in an IComponentRegistrar feels
  questionable`.
- **Every engine's `XTypeIdInterner()` is public,** though no consumer needs to call one now.
- **Every engine has a testing registrar of its own that does `dbPool.ConnectionStringFor(name)`.** A single seam in
  Compze.Sql.Common could replace them all.
- **The READMEs of Compze.Sql.Sqlite, .MicrosoftSql, .MySql and .PostgreSql say "For Compze internal use only",** while
  each package's description, and the docs, have consumers call its `XDomainDatabase(...)`.
