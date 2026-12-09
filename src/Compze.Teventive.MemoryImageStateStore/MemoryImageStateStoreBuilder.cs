using System.Reflection;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private;
using Compze.Teventive.MemoryImageStateStore._private.Files;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Indexes;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.MemoryImageStateStore._private.Tables;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates._internal;
using Compze.Threading;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares, where a memory image state store is composed, the taggregate classes it keeps, its indexes, and where it stores what it commits.<br/>
/// The store is a memory image of taggregates: every one held in memory for the container's life, rebuilt at its start from a snapshot of<br/>
/// each, which the storage declared here keeps.</summary>
public sealed class MemoryImageStateStoreBuilder
{
   readonly IComponentRegistrar _registrar;
   readonly Dictionary<Type, Func<TaggregateInstantiator, SnapshotableTaggregateClass>> _taggregateClasses = new();
   readonly List<TaggregateClassDeclaration> _classDeclarations = [];
   readonly Dictionary<Type, Type> _snapshotTypes = new();
   readonly List<Type> _classesResolvedFromTheRoot = [];
   readonly List<Func<TaggregateMemoryImageStateStore, ITaggregateIndexMaintenance>> _indexes = [];
   readonly HashSet<(Type TaggregateClass, Type KeyType)> _indexTypes = [];
   Func<IRootResolver, IReadOnlyList<SnapshotableTaggregateClass>, ITaggregateStorage>? _storage;
   TaggregateFilesBuilder? _files;
   TaggregateRowsBuilder? _rows;
   WaitTimeout? _waitForAnotherMemoryImageToReleaseTheStorage;
   LoadingThreads? _loadingThreads;

   WaitTimeout WaitForAnotherMemoryImageToReleaseTheStorage => _waitForAnotherMemoryImageToReleaseTheStorage ?? WaitTimeout.Zero;

   ///<summary>The threads each load runs on: as <see cref="LoadingOnThreads"/> declares, or as many as the machine has physical cores.</summary>
   LoadingThreads LoadingThreads => _loadingThreads ?? new LoadingThreads(Environment.PhysicalCoreCount);

   internal MemoryImageStateStoreBuilder(IComponentRegistrar registrar) => _registrar = registrar;

   ///<summary>Declares that the store keeps the taggregate class that <paramref name="createEmpty"/> builds new, empty instances of,<br/>
   /// handed the container's <see cref="TaggregateDependencies"/>, for the store to restore from snapshots and to create:<br/>
   /// <c>store.Taggregate(dependencies =&gt; new Vocab(dependencies))</c>. The class and its snapshot type are inferred from the instances it builds.</summary>
   ///<remarks>A factory, not a parameterless constructor, so that the taggregates can be handed what they need. To hand them services<br/>
   /// of the container, use <see cref="Taggregate{TTaggregate}(ComponentRegistration{TTaggregate})"/>.</remarks>
   ///<remarks><b>A load restores many taggregates at once,</b> on several threads (<see cref="LoadingOnThreads"/>): <paramref name="createEmpty"/>,<br/>
   /// and the class's constructor and <see cref="ISnapshotable{TSelf,TSnapshot}.RestoreFrom"/>, run for different taggregates at the same time.<br/>
   /// So a restore must not share mutable state with another's, such as a cache or a table in a static field, unless that state is thread safe.</remarks>
   public MemoryImageStateStoreBuilder Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot> =>
      Declare<TTaggregate, TSnapshot>(TaggregateClassDeclaration.BuiltBy(dependencies => (TTaggregate)createEmpty(dependencies)));

   ///<summary>Declares that the store keeps the taggregate class that <paramref name="registration"/>, a registration of the container,<br/>
   /// builds new, empty instances of: for a class whose instances need services of the container, as many as its constructor takes,<br/>
   /// besides the <see cref="TaggregateDependencies"/> it resolves as any other service, such as<br/>
   /// <c>store.Taggregate(TrackedTransient.For&lt;VocabNote&gt;().CreatedBy((TaggregateDependencies dependencies, Dictionary dictionary) =&gt; new VocabNote(dependencies, dictionary)))</c>.<br/>
   /// The snapshot type is found from the class's <see cref="ISnapshotable{TSelf,TSnapshot}"/>.</summary>
   ///<remarks>The store registers <paramref name="registration"/>, and resolves a new instance from the container's root each time it<br/>
   /// restores one: each taggregate at the load and at a reload, and each copy a unit of work gets for update. So the services are the<br/>
   /// root's, and must be singletons, since a taggregate outlives every scope. A registration that takes a scoped service, directly or<br/>
   /// through a tracked transient it takes, is refused when the container is built, with a message naming the class and the scoped<br/>
   /// service, the same whichever container Compze builds on. The registration<br/>
   /// must be a <see cref="Lifestyle.TrackedTransient"/>, so that each instance is new, and the class mustn't be <see cref="IDisposable"/>:<br/>
   /// the root disposes a tracked transient only with the container, so it would hold every instance the store built.<br/>
   /// <b>A taggregate's state must be its own.</b> Its services are for what it does with its own state. Reaching other taggregates<br/>
   /// through a service is what Compze doesn't recommend: a unit of work changes a private copy, so what a taggregate computes from<br/>
   /// other taggregates goes stale.</remarks>
   ///<remarks><b>A load restores many taggregates at once,</b> on several threads (<see cref="LoadingOnThreads"/>): the registration, and the class's<br/>
   /// constructor and <see cref="ISnapshotable{TSelf,TSnapshot}.RestoreFrom"/>, run for different taggregates at the same time. So a restore<br/>
   /// must not share mutable state with another's, such as a cache in a service, unless that state is thread safe.</remarks>
   public MemoryImageStateStoreBuilder Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class, ITaggregate
   {
      AssertBuildsInstancesTheStoreCanKeep(registration);
      return (MemoryImageStateStoreBuilder)DeclareRegisteredMethod.MakeGenericMethod(typeof(TTaggregate), SnapshotTypeOf<TTaggregate>())
                                                       .Invoke(this, BindingFlags.DoNotWrapExceptions, binder: null, [registration], culture: null)!;
   }

   static readonly MethodInfo DeclareRegisteredMethod = typeof(MemoryImageStateStoreBuilder).GetMethod(nameof(DeclareRegistered), BindingFlags.NonPublic | BindingFlags.Instance)!;

   MemoryImageStateStoreBuilder DeclareRegistered<TTaggregate, TSnapshot>(ComponentRegistration<TTaggregate> registration)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      var declared = Declare<TTaggregate, TSnapshot>(TaggregateClassDeclaration.ResolvedFromTheRoot<TTaggregate>());
      _registrar.Register(registration);
      _classesResolvedFromTheRoot.Add(typeof(TTaggregate));
      return declared;
   }

   ///<summary>The taggregate classes declared with a registration of the container, whose instances the store resolves from the<br/>
   /// container's root, which the store's own registration declares, so that building the container refuses one whose registration<br/>
   /// takes a scoped service.</summary>
   internal IReadOnlyList<Type> ClassesResolvedFromTheRoot => _classesResolvedFromTheRoot;

   static void AssertBuildsInstancesTheStoreCanKeep<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class
   {
      Argument.Assert(registration.Lifestyle == Lifestyle.TrackedTransient,
                      () => $"{typeof(TTaggregate).FullName} is declared to the memory image state store with a {registration.Lifestyle} registration. The store builds a new instance each time it restores one, so the registration must be a {nameof(Lifestyle.TrackedTransient)}: TrackedTransient.For<{typeof(TTaggregate).Name}>().CreatedBy(...).");
      Argument.Assert(!typeof(IDisposable).IsAssignableFrom(typeof(TTaggregate)),
                      () => $"{typeof(TTaggregate).FullName} is IDisposable. The memory image state store builds it through the container's root, which disposes a tracked transient only with the container, so the container would hold every instance the store built. A taggregate built through the container can't be IDisposable.");
   }

   static Type SnapshotTypeOf<TTaggregate>()
   {
      var snapshotables = typeof(TTaggregate).GetInterfaces()
                                             .Where(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ISnapshotable<,>) && it.GenericTypeArguments[0] == typeof(TTaggregate))
                                             .ToList();
      Argument.Assert(snapshotables.Count == 1,
                      () => $"{typeof(TTaggregate).FullName} implements ISnapshotable<{typeof(TTaggregate).Name}, TSnapshot> {snapshotables.Count} times. The memory image state store keeps a class that implements it once, for a snapshot type of its own.");
      return snapshotables[0].GenericTypeArguments[1];
   }

   MemoryImageStateStoreBuilder Declare<TTaggregate, TSnapshot>(TaggregateClassDeclaration declaration)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      State.Assert(!_taggregateClasses.ContainsKey(typeof(TTaggregate)), () => $"{typeof(TTaggregate).FullName} is declared twice for the memory image state store.");
      _taggregateClasses.Add(typeof(TTaggregate), instantiator => SnapshotableTaggregateClass.For<TTaggregate, TSnapshot>(() => instantiator.Create<TTaggregate>()));
      _classDeclarations.Add(declaration);
      _snapshotTypes.Add(typeof(TTaggregate), typeof(TSnapshot));
      return this;
   }

   ///<summary>The declarations of the classes declared by now.</summary>
   internal IEnumerable<TaggregateClassDeclaration> ClassDeclarations() => _classDeclarations;

   ///<summary>Declares an <see cref="ITaggregateIndex{TTaggregate,TKey}"/>, which files each <typeparamref name="TTaggregate"/> under the<br/>
   /// keys <paramref name="keysOf"/> gives from its state. The container then resolves it.</summary>
   ///<remarks>An index is known by its taggregate class and key type, as the container resolves it, so a class has at most one index<br/>
   /// by each key type: two indexes of one class need key types of their own. Declaring a second throws.<br/>
   /// <paramref name="keysOf"/> gives keys from the taggregate's own state alone, the same each time for the same state, and changes<br/>
   /// nothing, since it runs on instances other threads read at the same time. A load runs it for many taggregates at once, on its<br/>
   /// threads (<see cref="LoadingOnThreads"/>), so whatever it shares with its other runs, such as a cache of its own, must be thread safe.<br/>
   /// What a lookup costs, and what a lookup during a commit can find, is in <see cref="ITaggregateIndex{TTaggregate,TKey}"/>'s documentation.</remarks>
   public MemoryImageStateStoreBuilder Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> keysOf) where TTaggregate : class, ITaggregate where TKey : notnull
   {
      State.Assert(_indexTypes.Add((typeof(TTaggregate), typeof(TKey))),
                   () => $"The memory image state store already has an index of {typeof(TTaggregate).FullName} by {typeof(TKey).FullName}, and an index is known by its taggregate class and key type alone. Give each index a key type of its own.");
      _indexes.Add(store => new TaggregateIndex<TTaggregate, TKey>(store, keysOf));
      _registrar.Register(Singleton.For<ITaggregateIndex<TTaggregate, TKey>>().CreatedBy((TaggregateMemoryImageStateStore store) => store.Index<TTaggregate, TKey>()));
      return this;
   }

   ///<summary>Declares that the store keeps what it commits in JSON files, in <paramref name="folder"/>: a file for each taggregate, in a<br/>
   /// folder for each class, which <paramref name="declare"/> declares, holding exactly what Compze's serializer of snapshots makes of the<br/>
   /// taggregate's snapshot. A unit of work's files are written all or none. The container then resolves <see cref="ITaggregateJsonFiles"/>,<br/>
   /// which gives each file's path and text and restores a taggregate from that text.</summary>
   ///<remarks><b>The container registers Compze's serializer of snapshots,</b> with Compze.Serialization.SystemTextJson's<br/>
   /// <c>SystemTextJsonTaggregateSnapshotSerializer()</c>. A snapshot is a consumer's type, so the store serializes it as Compze serializes every<br/>
   /// consumer's type it keeps: a polymorphic value in it is written with the <c>TypeId</c> the type map gives its type, which needs a<br/>
   /// mapping, so that its type can be renamed freely. The snapshot type itself needs none.</remarks>
   ///<remarks><b>One memory image at a time uses the files,</b> whichever process on the machine it is in: the store's first load takes the<br/>
   /// lock of its files, a file in its own folder, and holds it until the container is disposed, and the operating system releases it<br/>
   /// when the process dies. A second memory image, in another process or another container of the same process, is refused at its first<br/>
   /// load with a <see cref="TimeoutException"/> that names the folder and the holder: what for, which process, on which machine, since<br/>
   /// when. Unless it is declared to wait for the holder to release the files, with <see cref="WaitingForAnotherMemoryImageToReleaseTheStorage"/>.</remarks>
   ///<remarks>The store keeps its own files, its lock, its journals and temporary files, in <c>.state-store</c> under <paramref name="folder"/>.<br/>
   /// A consumer whose files are in version control ignores that folder.<br/>
   /// <b>A unit of work that writes the files can't also hold a database connection,</b> by default. The files and a database commit<br/>
   /// one after the other, and a crash between their commits would lose the files' change, or, in an endpoint with exactly-once<br/>
   /// delivery, deliver a tevent about a change that was lost, or count a tessage as handled while its change was lost. So such a unit<br/>
   /// of work is refused, and rolls back: with a message naming both when the connection is Compze's, as the tevent store's and the<br/>
   /// exactly-once outbox's and inbox's are; by .NET itself for a SQL Server connection opened outside Compze. A PostgreSQL or MySQL<br/>
   /// connection opened outside Compze isn't seen. A unit of work that only reads the store is never refused, and a container<br/>
   /// may hold this store and the tevent store: only one transaction holding both is refused. A consumer to whom that loss is<br/>
   /// acceptable declares <see cref="TaggregateFilesBuilder.AcceptingNonAtomicCommitsWithADatabase"/>.<br/>
   /// The files commit as their transaction's one durable participant, in a single phase, so they never commit as part of a<br/>
   /// distributed transaction. A failure while writing a commit's journal rolls the unit of work back. <b>A failure after the journal<br/>
   /// is written stops the process</b> (<see cref="Environment.FailFast(string)"/>), such as a file another program holds for more<br/>
   /// than about two seconds: the commit has happened, and the next start finishes it from its journal.</remarks>
   ///<remarks><b>What a commit survives:</b> a crash of the process, yes: the next start finishes it from its journal, or discards it whole if the<br/>
   /// crash came before its journal was written. A power loss or a system crash, not necessarily: the store writes its journals and files<br/>
   /// without flushing them to the disk, so such a loss can lose the commits shortly before it, or tear their journals and files. A torn journal<br/>
   /// or file fails the next start loudly rather than be loaded: a journal naming it and saying what to do, a file naming it.<br/>
   /// A load cache, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's, compares only each file's length and last write time, which a<br/>
   /// torn file usually keeps. So while the store is open it keeps a marker in its own folder, and a start that finds the marker left from<br/>
   /// before the machine last started reads every file once, rather than trust the cache. The store keeps the marker as it closes too if a file<br/>
   /// it holds was written in the minute before, since that file may not be on the disk yet. After a crash of the process alone the cache is<br/>
   /// trusted, as that tears nothing.</remarks>
   public MemoryImageStateStoreBuilder StoredInJsonFiles(DirectoryInfo folder, Action<TaggregateFilesBuilder> declare) =>
      DeclareFiles(_ => folder, servicesTheFolderIsFoundWith: [], declare);

   ///<summary>As <see cref="StoredInJsonFiles(DirectoryInfo,Action{TaggregateFilesBuilder})"/>, for a folder that a service of<br/>
   /// the container knows: <c>store.StoredInJsonFiles((CorpusPaths paths) => paths.Corpus, files => ...)</c>.</summary>
   ///<remarks>The service is resolved from the container's root when the store is built, at its first use, or when<br/>
   /// <see cref="ITaggregateJsonFiles"/> is first resolved. So it can't be scoped: a <typeparamref name="TService"/> that is scoped, or takes<br/>
   /// a scoped service, directly or through a tracked transient it takes, is refused when the container is built, with a message naming<br/>
   /// the scoped service, the same whichever container Compze builds on.</remarks>
   public MemoryImageStateStoreBuilder StoredInJsonFiles<TService>(Func<TService, DirectoryInfo> folderWith, Action<TaggregateFilesBuilder> declare) where TService : class =>
      DeclareFiles(resolver => folderWith(resolver.Resolve<TService>()), servicesTheFolderIsFoundWith: [typeof(TService)], declare);

   ///<summary>Declares the store's JSON files, in the folder <paramref name="folderWith"/> finds with the<br/>
   /// <paramref name="servicesTheFolderIsFoundWith"/>, which it resolves from the container's root: the registration of<br/>
   /// <see cref="ITaggregateJsonFiles"/> declares them, so that building the container refuses a scoped one.</summary>
   MemoryImageStateStoreBuilder DeclareFiles(Func<IRootResolver, DirectoryInfo> folderWith, IReadOnlyList<Type> servicesTheFolderIsFoundWith, Action<TaggregateFilesBuilder> declare)
   {
      var files = new TaggregateFilesBuilder();
      declare(files);
      _files = files;
      DeclareStorage((resolver, _) => new TaggregateFileStorage(resolver.Resolve<TaggregateJsonFiles>(),
                                                                files.LoadCache,
                                                                files.IsOnAFileSystemInMemory ? resolver.Resolve<FileSystemInMemory>() : FilesOnDisk.Instance,
                                                                files.IsAcceptingNonAtomicCommitsWithADatabase,
                                                                WaitForAnotherMemoryImageToReleaseTheStorage,
                                                                LoadingThreads));
      _registrar.Register(Singleton.For<ITaggregateJsonFiles, TaggregateJsonFiles>()
                                   .ResolvingFromTheRoot(servicesTheFolderIsFoundWith)
                                   .CreatedBy((IRootResolver resolver, ITaggregateSnapshotSerializer serializer, TaggregateInstantiator instantiator) =>
                                                 new TaggregateJsonFiles(folderWith(resolver), files.Declarations, new SnapshotJson(serializer, DeclaredClasses(instantiator)))));
      if(files.IsOnAFileSystemInMemory)
         _registrar.Register(files.FileSystemInMemoryOfAnotherContainer is {} anotherContainers
                                ? Singleton.For<IFileSystemInMemory, FileSystemInMemory>().Instance(anotherContainers)
                                : Singleton.For<IFileSystemInMemory, FileSystemInMemory>().CreatedBy(() => new FileSystemInMemory()));
      return this;
   }

   ///<summary>Declares that the store keeps what it commits in tables of the domain database: the database the container declares, such as<br/>
   /// with <c>PgSqlDomainDatabase(...)</c>, beside the store's SQL layer for it, such as <c>PgSqlMemoryImageStateStoreSqlLayer()</c>,<br/>
   /// of the package Compze.Teventive.MemoryImageStateStore.PostgreSql or its siblings for SQL Server and MySQL. A row for each<br/>
   /// taggregate holds the name <paramref name="declare"/> declares for its class, and exactly what Compze's serializer of snapshots makes<br/>
   /// of its snapshot, which the container registers, as for <see cref="StoredInJsonFiles(DirectoryInfo,Action{TaggregateFilesBuilder})"/>.<br/>
   /// A unit of work commits as one database transaction, which also holds whatever else the unit of work writes to the<br/>
   /// domain database, such as an exactly-once endpoint's inbox and outbox.</summary>
   ///<remarks><b>One memory image at a time uses the tables,</b> whichever process, on whichever machine, it is in: the store is built to be<br/>
   /// fast for one process. Its first load takes a process lock of the domain database, the kind an exactly-once endpoint holds, and holds<br/>
   /// it until the container is disposed: the database releases it when the holder's process dies. A second memory image is refused at its<br/>
   /// first load with a <see cref="TimeoutException"/> that names the holder: what for, which process, on which machine, since when. Unless<br/>
   /// it is declared to wait for the holder to release the tables, with <see cref="WaitingForAnotherMemoryImageToReleaseTheStorage"/>.<br/>
   /// One lock for the database, whichever classes a store keeps: two stores can't share a database, even with classes of their own.</remarks>
   ///<remarks>What the store holds in memory is what the tables hold, since nothing else writes them, so it reads them only as it loads, and<br/>
   /// every read reads memory, with no round trip to the database. A unit of work's rows are written in its transaction as the transaction<br/>
   /// prepares, so they commit, or roll back, with it. Should the database session holding the lock die, as when the database becomes<br/>
   /// unreachable, another memory image may take the tables: the store logs it, and fails every unit of work that changes it from then on.</remarks>
   ///<remarks>If the outcome of a unit of work that wrote rows is in doubt, the memory image stops serving its state before releasing the<br/>
   /// taggregates' locks. Once open units of work finish, the next use reloads the committed rows and rebuilds the indexes. A use that<br/>
   /// cannot yet recover the image throws. A failed reload leaves the image stopped until a subsequent use recovers it.</remarks>
   ///<remarks><b>A load deserializes the rows as they arrive,</b> on the loading threads (<see cref="LoadingOnThreads"/>), while the rest are<br/>
   /// still being read. <b>A cache</b> that a package of its own plugs in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's<br/>
   /// <c>StartingFromAMemoryPackCache(folder)</c>, has a load read only each row's id and the hash of its snapshot, which the database computes<br/>
   /// whenever the row is written, take each snapshot the cache holds with the row's hash from the cache, and read only the other rows.<br/>
   /// Whatever changed a row, the store, a restored backup or a change by hand, changed its hash, so the cache can't hold it stale.<br/>
   /// The tables of an earlier version of the store get the hash's column at the first start, which computes the hash of every row.</remarks>
   public MemoryImageStateStoreBuilder StoredInTheDomainDatabase(Action<TaggregateRowsBuilder> declare)
   {
      var rows = new TaggregateRowsBuilder();
      declare(rows);
      _rows = rows;
      return DeclareStorage((resolver, classes) => new TaggregateTableStorage(resolver.Resolve<IMemoryImageStateStoreSqlLayer>(),
                                                                              new SnapshotJson(resolver.Resolve<ITaggregateSnapshotSerializer>(), classes),
                                                                              new TaggregateClassNames(rows.NamesByClass, classes),
                                                                              WaitForAnotherMemoryImageToReleaseTheStorage,
                                                                              LoadingThreads,
                                                                              rows.LoadCache));
   }

   ///<summary>Has the store's first load wait at most <paramref name="atMost"/> for another memory image to release the storage, its files or<br/>
   /// its tables, instead of failing at once: for a hand-over, as when a process starts its successor and the successor takes over the store<br/>
   /// once the process has disposed its container. If the other memory image still holds the storage when the wait has passed, the load<br/>
   /// fails with a <see cref="TimeoutException"/> that names the holder.</summary>
   ///<remarks>Compze doesn't tell the holder that another memory image waits for the storage: the consumer's own hand-over does that. The wait<br/>
   /// tries to take the storage's lock again and again, a few times a second, so it isn't fair: whoever tries first after a release takes it.<br/>
   /// The first load waits on whichever thread uses the store first, or calls <see cref="IMemoryImageStateStore.LoadFromStorage"/>. Every other<br/>
   /// use meanwhile waits for that load, as for any first load: for at most Compze.Threading's <see cref="LockTimeout.Default"/>, so a longer<br/>
   /// wait for the storage fails them. Calling <see cref="IMemoryImageStateStore.LoadFromStorage"/> at the application's start keeps them out of it.</remarks>
   public MemoryImageStateStoreBuilder WaitingForAnotherMemoryImageToReleaseTheStorage(WaitTimeout atMost)
   {
      //review-naming: WaitingForAnotherMemoryImageToReleaseTheStorage, and its parameter atMost.
      State.Assert(_waitForAnotherMemoryImageToReleaseTheStorage == null, () => "How long the store waits for another memory image to release the storage is declared twice.");
      _waitForAnotherMemoryImageToReleaseTheStorage = atMost;
      return this;
   }

   ///<summary>Has each load run on at most <paramref name="atMost"/> threads, the thread that loads included: the threads that read what the storage<br/>
   /// holds, deserialize each snapshot and restore each taggregate from it, then build the indexes. Without it, a load runs on as many threads as the machine has<br/>
   /// physical cores (<see cref="EnvironmentCE.extension(Environment).PhysicalCoreCount"/>), not hardware threads<br/>
   /// (<see cref="Environment.ProcessorCount"/>): the second hardware thread of a core adds little to such work, while it takes what slack the<br/>
   /// machine has from everything else running on it. Fewer than one is refused.</summary>
   ///<remarks>For an application that shares its machine with work that a burst of load at its start would slow, fewer threads, down to one,<br/>
   /// which loads on the thread that loads alone. More threads where a measurement on the machine shows that they shorten the load.</remarks>
   ///<remarks>The indexes are built on the threads in two steps: first, the key functions run for many taggregates at once, each<br/>
   /// taggregate's for every index of its class; then many indexes at once file the taggregates under the keys, each index on one thread.<br/>
   /// A load of no more taggregates than one thread takes at a time runs on the thread that loads alone, whatever is declared, and so does<br/>
   /// the building of its indexes, key functions and filing both. The threads are started for each piece of work, and end with it.</remarks>
   public MemoryImageStateStoreBuilder LoadingOnThreads(int atMost)
   {
      //review-naming: LoadingOnThreads, and its parameter atMost.
      State.Assert(_loadingThreads == null, () => "How many threads the store loads on is declared twice.");
      _loadingThreads = new LoadingThreads(atMost);
      return this;
   }

   MemoryImageStateStoreBuilder DeclareStorage(Func<IRootResolver, IReadOnlyList<SnapshotableTaggregateClass>, ITaggregateStorage> storage)
   {
      State.Assert(_storage == null, () => "The memory image state store's storage is declared twice.");
      _storage = storage;
      return this;
   }

   ///<summary>Asserts, once everything is declared, that the declarations fit together: that a store kept in files declares the files<br/>
   /// of each class it keeps, and of no other, that no two classes share a folder, that a store kept in tables names each class it keeps,<br/>
   /// and no other, and that the cache it starts from, if any, can hold each class's snapshots.</summary>
   internal void AssertDeclarationsFitTogether()
   {
      AssertEveryClassKeptInTablesIsNamed();
      AssertTheCacheCanHoldEachClass(_files?.LoadCache ?? _rows?.LoadCache?.Format);
      if(_files == null) return;
      var filesDeclared = _files.Declarations.ToList();
      var keptWithoutFiles = _taggregateClasses.Keys.Where(kept => filesDeclared.None(it => it.TaggregateClass == kept)).Select(it => it.FullName).ToList();
      State.Assert(keptWithoutFiles.None(), () => $"The memory image state store is kept in files, and no files are declared for {string.Join(", ", keptWithoutFiles)}. Declare each class's files where the store is composed.");
      var filesOfClassesNotKept = filesDeclared.Where(it => !_taggregateClasses.ContainsKey(it.TaggregateClass)).Select(it => it.TaggregateClass.FullName).ToList();
      State.Assert(filesOfClassesNotKept.None(), () => $"Files are declared for {string.Join(", ", filesOfClassesNotKept)}, which the memory image state store isn't declared to keep.");
      var sharingAFolder = filesDeclared.SelectMany(one => filesDeclared.Where(other => other != one && one.SharesFilesWith(other)).Select(other => new[] { one, other })).FirstOrDefault();
      State.Assert(sharingAFolder == null,
                   () => $"The files of {sharingAFolder![0].TaggregateClass.FullName}, in \"{sharingAFolder[0].Folder}\", and of {sharingAFolder[1].TaggregateClass.FullName}, in \"{sharingAFolder[1].Folder}\", share a folder. Each class's files need a folder of their own.");
   }

   void AssertTheCacheCanHoldEachClass(ILoadCacheFormat? cache)
   {
      if(cache == null) return;
      foreach(var snapshotType in _snapshotTypes.Values) cache.AssertCanHold(snapshotType);
   }

   ///<summary>Asserts, for a store kept in tables, that each class it keeps is named, and no class it doesn't keep.</summary>
   void AssertEveryClassKeptInTablesIsNamed()
   {
      if(_rows == null) return;
      var keptWithoutAName = _taggregateClasses.Keys.Where(kept => !_rows.NamesByClass.ContainsKey(kept)).Select(it => it.FullName).ToList();
      State.Assert(keptWithoutAName.None(), () => $"The memory image state store is kept in tables, and no name in the rows is declared for {string.Join(", ", keptWithoutAName)}. Declare each class's name where the store is composed: rows => rows.ClassNamed<TTaggregate>(name).");
      var namedButNotKept = _rows.NamesByClass.Keys.Where(it => !_taggregateClasses.ContainsKey(it)).Select(it => it.FullName).ToList();
      State.Assert(namedButNotKept.None(), () => $"Names in the rows are declared for {string.Join(", ", namedButNotKept)}, which the memory image state store isn't declared to keep.");
   }

   ///<summary>The store, keeping the classes declared, and building their instances through <paramref name="instantiator"/>.</summary>
   internal TaggregateMemoryImageStateStore Build(TaggregateUnitsOfWork unitsOfWork, IRootResolver resolver, TaggregateInstantiator instantiator)
   {
      var classes = DeclaredClasses(instantiator);
      var storage = _storage?.Invoke(resolver, classes) ?? NoStorage.Instance;
      return new(unitsOfWork, classes, _indexes, storage, LoadingThreads);
   }

   IReadOnlyList<SnapshotableTaggregateClass> DeclaredClasses(TaggregateInstantiator instantiator) => [.._taggregateClasses.Values.Select(declare => declare(instantiator))];
}
