- **Breaking: a store kept in tables holds each row's class by the class's `TypeId`, and `TaggregateRowsBuilder.ClassNamed`
  is gone.** A class's rows are read whatever the class is renamed to or moved to, with no name declared for it.
  - Map each taggregate class the store keeps in tables, as you map your tevents: `map.Map<User>("<a GUID of its own>")`.
    A class with no mapping makes the store's first use throw, naming the class.
  - Delete your `ClassNamed` calls. `StoredInTheDomainDatabase()` now takes no argument unless you declare a cache:
    `StoredInTheDomainDatabase(rows => rows.StartingFromAMemoryPackCache(folder))`.
  - Tables an earlier version wrote must be converted before this version starts on them: rename the column
    `ClassName` of `MemoryImageStateStoreTaggregate` to `TypeId`, and replace each row's class name with its class's
    `TypeId` as the type map writes it, `ITypeMap.GetId(typeof(User)).CanonicalString`, such as
    `b9d058e1-dcf9-4657-9a1e-e4f38da826d0, 0`. Without the conversion, the store's first load fails on the missing column.
  - The load cache of a store kept in tables names each class's file by the class's `TypeId`, so its first start
    after the upgrade reads every row once, and writes the cache anew. Delete the files the earlier version left in
    the cache's folder.
- **A store kept in files can keep a class's files in the folder named by the GUID the type map maps the class to:**
  `FolderOf<User>()`, with no name. So renaming or moving the class changes no path. The store declares the class's
  assembly to the type map itself, and a class mapped to no GUID of its own makes the store's first use throw, naming it.
  `FolderOf<User>("users")` keeps a folder of the name you give.
