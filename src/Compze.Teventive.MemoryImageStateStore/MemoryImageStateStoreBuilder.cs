using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Contracts;
using Compze.SystemBX;
using Compze.Teventive.MemoryImageStateStore._private;
using Compze.Teventive.MemoryImageStateStore._private.Declarations;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Threading;
using Compze.TypeIdentifiers;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares, where a memory image state store is composed, where it persists its taggregates, and which classes it persists there:<br/>
/// in the domain database (<see cref="StoreInDomainDatabase"/>), in JSON files (<see cref="StoreInJsonFiles"/>), or some in each, or<br/>
/// nowhere (<see cref="HoldInMemoryOnly"/>).<br/>
/// The store is a memory image of taggregates: every one held in memory for the container's life, rebuilt at its start from a snapshot of<br/>
/// each, which the storages declared here hold.</summary>
///<remarks><b>With both storages, it is still one memory image:</b> its taggregates are read, changed and indexed alike, wherever their class is<br/>
/// persisted, and <see cref="IMemoryImageStateStore.ConsistentRead{TResult}"/> reads them all from one committed state.<br/>
/// A unit of work that changes taggregates of both is rejected, since the files and a database can't commit as one, unless the files declare<br/>
/// <see cref="TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase"/>: the database then commits first, and the files after it.<br/>
/// Moving a class from one storage to the other moves none of its taggregates: the store loads each class only from where it is declared.</remarks>
public sealed class MemoryImageStateStoreBuilder
{
   readonly StoreDeclarations _declarations;
   TaggregateRowsBuilder? _rows;
   TaggregateFilesBuilder? _files;
   TaggregateClassesBuilder? _inMemoryOnly;
   WaitTimeout? _storageLockTimeout;
   LoadingThreads? _loadingThreads;

   ///<summary>The storages declared. The domain database comes first: a unit of work prepares its writes in this order, so the files, which can't<br/>
   /// commit atomically with a database, find it in the transaction already, and can say so if they reject it.</summary>
   IEnumerable<IStorageDeclaration> Storages => new IStorageDeclaration?[] { _rows, _files }.OfType<IStorageDeclaration>();

   WaitTimeout StorageLockTimeout => _storageLockTimeout ?? WaitTimeout.Zero;

   ///<summary>The threads each load runs on: as <see cref="LoadOnThreads"/> declares, or as many as the machine has physical cores.</summary>
   LoadingThreads LoadingThreads => _loadingThreads ?? new LoadingThreads(Environment.PhysicalCoreCount);

   internal MemoryImageStateStoreBuilder(IComponentRegistrar registrar) => _declarations = new StoreDeclarations(registrar);

   ///<summary>Declares that the store persists in JSON files, in <paramref name="folder"/>, the taggregate classes that<br/>
   /// <paramref name="declare"/> declares:<br/>
   /// <c>store.StoreInJsonFiles(folder, files => files.Taggregate(dependencies =&gt; new VocabNote(dependencies), folder: "vocab"))</c>.<br/>
   /// A file for each taggregate, in a folder for each class, holds what Compze's serializer of snapshots makes of the taggregate's<br/>
   /// snapshot, and the taggregate's <see cref="ITaggregate.Version"/> as a first member of its own, <c>"$version"</c>. A unit of work's<br/>
   /// files are written all or none. The container then resolves <see cref="ITaggregateJsonFiles"/>,<br/>
   /// which gives each file's path and text and restores a taggregate from that text.</summary>
   ///<remarks><b>A snapshot is a consumer's type,</b> so the store serializes it as Compze serializes every<br/>
   /// consumer's type it stores: a polymorphic value in it is written with the <c>TypeId</c> the type map gives its type, which needs a<br/>
   /// mapping, so that its type can be renamed freely. The snapshot type itself needs none. It must be a type that is serialized as a JSON<br/>
   /// object with members, since the version is a member beside them: a unit of work that changes a taggregate whose snapshot is another<br/>
   /// kind of value, such as a list, fails.</remarks>
   ///<remarks>A file without a version, such as one that an earlier version of Compze wrote, holds a taggregate at version 1, and gets the<br/>
   /// version when its taggregate next changes, or at a <see cref="IMemoryImageStateStore.WriteAllToStorage"/>.</remarks>
   ///<remarks><b>One memory image at a time uses the files,</b> whichever process on the machine it is in: the store's first load takes the<br/>
   /// lock of its files, a file in its own folder, and holds it until the container is disposed, and the operating system releases it<br/>
   /// when the process dies. A second memory image, in another process or another container of the same process, is rejected at its first<br/>
   /// load with a <see cref="TimeoutException"/> that names the folder and the holder: what for, which process, on which machine, since<br/>
   /// when. Unless it is declared to wait for the holder to release the files, with <see cref="WaitForStorageRelease"/>.</remarks>
   ///<remarks>The store has its own files, its lock, its journals and temporary files, in <c>.state-store</c> under <paramref name="folder"/>.<br/>
   /// A consumer whose files are in version control ignores that folder.<br/>
   /// <b>A unit of work that writes the files can't also hold a database connection,</b> by default. The files and a database commit<br/>
   /// one after the other, and a crash between their commits would lose the files' change, or, in an endpoint with exactly-once<br/>
   /// delivery, deliver a tevent about a change that was lost, or count a tessage as handled while its change was lost. So such a unit<br/>
   /// of work is rejected, and rolls back: with a message naming both when the connection is Compze's, as the tevent store's, the<br/>
   /// exactly-once outbox's and inbox's, and this store's own for the classes it persists in the domain database, are; by .NET itself<br/>
   /// for a SQL Server connection opened outside Compze. A PostgreSQL or MySQL connection opened outside Compze isn't seen. A unit of work that only reads the store is never rejected, and a container<br/>
   /// may hold this store and the tevent store: only one transaction holding both is rejected. A consumer to whom that loss is<br/>
   /// acceptable declares <see cref="TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase"/>.<br/>
   /// The files commit as their transaction's one durable participant, in a single phase, so they never commit as part of a<br/>
   /// distributed transaction. A failure while writing a commit's journal rolls the unit of work back. <b>A failure after the journal<br/>
   /// is written stops the process</b> (<see cref="Environment.FailFast(string)"/>), such as a file another program holds for more<br/>
   /// than about two seconds: the commit has happened, and the next start finishes it from its journal.</remarks>
   ///<remarks><b>What a commit survives:</b> a crash of the process, yes: the next start finishes it from its journal, or discards it whole if the<br/>
   /// crash came before its journal was written. A power loss or a system crash, not necessarily: the store writes its journals and files<br/>
   /// without flushing them to the disk, so such a loss can lose the commits shortly before it, or tear their journals and files. A torn journal<br/>
   /// or file fails the next start loudly rather than be loaded: a journal naming it and saying what to do, a file naming it.<br/>
   /// A load cache, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's, compares only each file's length and last write time, which a<br/>
   /// torn file usually retains. So while the store is open it has a marker in its own folder, and a start that finds the marker left from<br/>
   /// before the machine last started reads every file once, rather than trust the cache. The store leaves the marker as it closes too if a file<br/>
   /// it holds was written in the minute before, since that file may not be on the disk yet. After a crash of the process alone the cache is<br/>
   /// trusted, as that tears nothing.</remarks>
   public MemoryImageStateStoreBuilder StoreInJsonFiles(DirectoryInfo folder, Action<TaggregateFilesBuilder> declare) =>
      DeclareFiles(_ => folder, declare);

   ///<summary>As <see cref="StoreInJsonFiles"/>, for a folder that a service of<br/>
   /// the container knows: <c>store.StoreInJsonFiles((CorpusPaths paths) => paths.Corpus, files => ...)</c>.</summary>
   ///<remarks>The service is resolved from the container's root when the store is built, at its first use, or when<br/>
   /// <see cref="ITaggregateJsonFiles"/> is first resolved. So it can't be scoped: the root rejects a <typeparamref name="TService"/> that<br/>
   /// is scoped, or takes a scoped service, directly or through a tracked transient it takes.</remarks>
   public MemoryImageStateStoreBuilder StoreInJsonFiles<TService>(Func<TService, DirectoryInfo> getFolder, Action<TaggregateFilesBuilder> declare) where TService : class =>
      DeclareFiles(resolver => getFolder(resolver.Resolve<TService>()), declare);

   ///<summary>Declares the store's JSON files, in the folder <paramref name="getFolder"/> finds with the services it resolves from<br/>
   /// the container's root.</summary>
   MemoryImageStateStoreBuilder DeclareFiles(Func<IRootResolver, DirectoryInfo> getFolder, Action<TaggregateFilesBuilder> declare)
   {
      State.Assert(_files == null, () => "That the memory image state store persists taggregates in JSON files is declared twice. Declare all the classes it persists in files together.");
      _files = new TaggregateFilesBuilder(_declarations, getFolder);
      declare(_files);
      _files.RegisterServices(_declarations.Registrar);
      return this;
   }

   ///<summary>Declares that the store persists in tables of the domain database the taggregate classes that <paramref name="declare"/> declares:<br/>
   /// <c>store.StoreInDomainDatabase(database => database.Taggregate(dependencies =&gt; new User(dependencies)))</c>.<br/>
   /// The domain database is the one the container declares, such as with <c>PgSqlDomainDatabase(...)</c>, beside the store's SQL layer for it, such as <c>PgSqlMemoryImageStateStoreSqlLayer()</c>,<br/>
   /// of the package Compze.Teventive.MemoryImageStateStore.PostgreSql or its siblings for SQL Server and MySQL. A row for each<br/>
   /// taggregate holds its class's <see cref="TypeId"/>, which the <see cref="ITypeMap"/> gives it, its <see cref="ITaggregate.Version"/>, and<br/>
   /// exactly what Compze's serializer of snapshots makes of its snapshot, as for <see cref="StoreInJsonFiles"/>.<br/>
   /// <paramref name="declare"/> also declares the cache the rows are loaded from, if any.<br/>
   /// A unit of work commits as one database transaction, which also holds whatever else the unit of work writes to the<br/>
   /// domain database, such as an exactly-once endpoint's inbox and outbox.</summary>
   ///<remarks><b>Each class the store persists needs a mapping in the <see cref="ITypeMap"/>,</b> as a tevent does, in its assembly's<br/>
   /// <see cref="IAssemblyTypeMapper"/>: <c>map.Map&lt;User&gt;("&lt;a GUID of its own&gt;")</c>. So the class can be renamed or moved freely,<br/>
   /// and its rows still be read. The store declares each class's assembly to the type map itself. Without a mapping, the store's first<br/>
   /// use throws, naming the class. A store reads only the rows of the classes it persists: the rows of a class it no longer persists are left<br/>
   /// as they are.</remarks>
   ///<remarks><b>One memory image at a time uses the tables,</b> whichever process, on whichever machine, it is in: the store is built to be<br/>
   /// fast for one process. Its first load takes a process lock of the domain database, the kind an exactly-once endpoint holds, and holds<br/>
   /// it until the container is disposed: the database releases it when the holder's process dies. A second memory image is rejected at its<br/>
   /// first load with a <see cref="TimeoutException"/> that names the holder: what for, which process, on which machine, since when. Unless<br/>
   /// it is declared to wait for the holder to release the tables, with <see cref="WaitForStorageRelease"/>.<br/>
   /// One lock for the database, whichever classes a store persists in it: two stores can't share a database, even with classes of their own.</remarks>
   ///<remarks>What the store holds in memory is what the tables hold, since nothing else writes them, so it reads them only as it loads, and<br/>
   /// every read reads memory, with no round trip to the database. A unit of work's rows are written in its transaction as the transaction<br/>
   /// prepares, so they commit, or roll back, with it. Should the database session holding the lock die, as when the database becomes<br/>
   /// unreachable, another memory image may take the tables: the store logs it, and fails every unit of work that changes it from then on.</remarks>
   ///<remarks>If the outcome of a unit of work that wrote rows is in doubt, the memory image stops serving its state before releasing the<br/>
   /// taggregates' locks. Once open units of work finish, the next use reloads the committed rows and rebuilds the indexes. A use that<br/>
   /// cannot yet recover the image throws. A failed reload leaves the image stopped until a subsequent use recovers it.</remarks>
   ///<remarks><b>A load deserializes the rows as they arrive,</b> on the loading threads (<see cref="LoadOnThreads"/>), while the rest are<br/>
   /// still being read. <b>A cache</b> that a package of its own plugs in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's<br/>
   /// <c>UseMemoryPackCache(folder)</c>, has a load read only each row's id, its version and the hash of its snapshot, which the database<br/>
   /// computes whenever the row is written, take each snapshot the cache holds with the row's version and hash from the cache, and read only<br/>
   /// the other rows.<br/>
   /// Whatever changed a row, the store, a restored backup or a change by hand, changed its hash, so the cache can't hold it stale.</remarks>
   public MemoryImageStateStoreBuilder StoreInDomainDatabase(Action<TaggregateRowsBuilder> declare)
   {
      State.Assert(_rows == null, () => "That the memory image state store persists taggregates in the domain database is declared twice. Declare all the classes it persists there together.");
      _rows = new TaggregateRowsBuilder(_declarations);
      declare(_rows);
      return this;
   }

   ///<summary>Declares that the store persists nothing, and holds in memory only the taggregate classes that <paramref name="declare"/> declares:<br/>
   /// <c>store.HoldInMemoryOnly(memory => memory.Taggregate(dependencies =&gt; new Vocab(dependencies)))</c>. Every taggregate is gone once the<br/>
   /// container is disposed. For specifications, and for state that needn't outlive the process.</summary>
   ///<remarks>A store that persists any class persists every one: this can't be combined with <see cref="StoreInDomainDatabase"/> or<br/>
   /// <see cref="StoreInJsonFiles"/>.</remarks>
   public MemoryImageStateStoreBuilder HoldInMemoryOnly(Action<ITaggregateClassesBuilder> declare)
   {
      State.Assert(_inMemoryOnly == null, () => "That the memory image state store holds its taggregates in memory only is declared twice. Declare all its classes together.");
      _inMemoryOnly = new TaggregateClassesBuilder(_declarations, "memory only");
      declare(_inMemoryOnly);
      return this;
   }

   ///<summary>Has the store's first load wait at most <paramref name="timeout"/> for another memory image to release each storage, its files and<br/>
   /// its tables, instead of failing at once: for a handover, as when a process starts its successor and the successor takes over the store<br/>
   /// once the process has disposed its container. If the other memory image still holds the storage when the wait has passed, the load<br/>
   /// fails with a <see cref="TimeoutException"/> that names the holder.</summary>
   ///<remarks>Compze doesn't notify the holder that another memory image waits for the storage: the consumer's own handover does that. The wait<br/>
   /// tries to take the storage's lock again and again, a few times a second, so it isn't fair: whoever tries first after a release takes it.<br/>
   /// The first load waits on whichever thread uses the store first, or calls <see cref="IMemoryImageStateStore.LoadFromStorage"/>. Every other<br/>
   /// use meanwhile waits for that load, as for any first load: for at most Compze.Threading's <see cref="LockTimeout.Default"/>, so a longer<br/>
   /// wait for the storage fails them. Calling <see cref="IMemoryImageStateStore.LoadFromStorage"/> at the application's start avoids that.</remarks>
   public MemoryImageStateStoreBuilder WaitForStorageRelease(WaitTimeout timeout)
   {
      State.Assert(_storageLockTimeout == null, () => "How long the store waits for another memory image to release the storage is declared twice.");
      _storageLockTimeout = timeout;
      return this;
   }

   ///<summary>Has each load run on at most <paramref name="maxThreads"/> threads, the thread that loads included: the threads that read what the storage<br/>
   /// holds, deserialize each snapshot and restore each taggregate from it, then build the indexes. Without it, a load runs on as many threads as the machine has<br/>
   /// physical cores (<see cref="EnvironmentBX.extension(Environment).PhysicalCoreCount"/>), not hardware threads<br/>
   /// (<see cref="Environment.ProcessorCount"/>): the second hardware thread of a core adds little to such work, while it takes what slack the<br/>
   /// machine has from everything else running on it. Fewer than one is rejected.</summary>
   ///<remarks>For an application that shares its machine with work that a burst of load at its start would slow, fewer threads, down to one,<br/>
   /// which loads on the thread that loads alone. More threads where a measurement on the machine shows that they shorten the load.</remarks>
   ///<remarks>The indexes are built on the threads in two steps: first, the key functions run for many taggregates at once, each<br/>
   /// taggregate's for every index of its class; then many indexes at once file the taggregates under the keys, each index on one thread.<br/>
   /// A load of no more taggregates than one thread takes at a time runs on the thread that loads alone, whatever is declared, and so does<br/>
   /// the building of its indexes, key functions and filing both. The threads are started for each piece of work, and end with it.</remarks>
   public MemoryImageStateStoreBuilder LoadOnThreads(int maxThreads)
   {
      State.Assert(_loadingThreads == null, () => "How many threads the store loads on is declared twice.");
      _loadingThreads = new LoadingThreads(maxThreads);
      return this;
   }

   ///<summary>Asserts, once everything is declared, that the declarations fit together: that the store declares where it holds its taggregates, in<br/>
   /// storages or in memory only, and that each of those declares its classes, as <see cref="IStorageDeclaration.AssertValid"/> says.</summary>
   internal void AssertValid()
   {
      State.Assert(Storages.Any() || _inMemoryOnly != null,
                   $"The memory image state store doesn't declare where it persists its taggregates. Declare it, with the classes to persist there: {nameof(StoreInDomainDatabase)}, {nameof(StoreInJsonFiles)}, or, for a store that persists nothing, {nameof(HoldInMemoryOnly)}.");
      State.Assert(!Storages.Any() || _inMemoryOnly == null,
                   $"The memory image state store is declared to hold its taggregates in memory only, and to persist taggregates too. Declare every class in {nameof(StoreInDomainDatabase)} or {nameof(StoreInJsonFiles)}, or every one in {nameof(HoldInMemoryOnly)}.");
      foreach(var storage in Storages) storage.AssertValid();
      _inMemoryOnly?.AssertValid();
   }

   ///<summary>Declares that the container's <see cref="ITypeMap"/> covers the assembly of each class a storage holds by the class's<br/>
   /// <see cref="TypeId"/>, as that assembly maps its types.</summary>
   internal void RequireTypeMappings()
   {
      foreach(var storage in Storages) storage.RequireTypeMappings(_declarations.Registrar);
   }

   ///<summary>The declarations of the classes declared by now.</summary>
   internal IEnumerable<TaggregateClassDeclaration> GetClassDeclarations() => _declarations.Classes.Select(it => it.Declaration);

   ///<summary>The store, persisting the classes declared, and building their instances through <paramref name="instantiator"/>.</summary>
   internal TaggregateMemoryImageStateStore Build(TaggregateUnitsOfWork unitsOfWork, IRootResolver resolver, TaggregateInstantiator instantiator) =>
      new(unitsOfWork,
          _declarations.CreateSnapshotableClasses(instantiator),
          _declarations.Indexes,
          [..Storages.Select(it => it.CreateStorage(resolver, instantiator, StorageLockTimeout, LoadingThreads))],
          LoadingThreads);
}
