using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private;
using Compze.Teventive.MemoryImageStateStore._private.Declarations;
using Compze.Teventive.MemoryImageStateStore._private.Files;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Threading;
using Compze.TypeIdentifiers;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares the taggregate classes that a memory image state store persists in JSON files (<see cref="MemoryImageStateStoreBuilder.StoreInJsonFiles"/>),<br/>
/// the folder each class's files are in, their indexes, and the options that apply to all the files.</summary>
///<remarks>Write the options for all the files first, before the classes, so that none reads as an option of the class declared<br/>
/// before it: <c>files => files.AllowNonAtomicCommitsWithDatabase().Taggregate(dependencies =&gt; new VocabNote(dependencies), folder: "vocab")</c>.<br/>
/// They are <see cref="AllowNonAtomicCommitsWithDatabase"/>, the in-memory file system for specifications in the<br/>
/// Compze.Teventive.MemoryImageStateStore.Testing namespace (<see cref="TaggregateFilesBuilderTestingExtensions.UseInMemoryFileSystem(TaggregateFilesBuilder)"/>), and a<br/>
/// cache a package of its own plugs in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's <c>UseMemoryPackCache()</c>.</remarks>
///<remarks><b>The folder of a class's files</b> is a folder under the store's folder: by default, the folder named by the GUID that the<br/>
/// <see cref="ITypeMap"/> maps the class to, such as <c>b9d058e1-dcf9-4657-9a1e-e4f38da826d0</c>, so that the class can be renamed or moved<br/>
/// freely. Name the folder for files that people read by their paths, such as in version control. The file of each taggregate is<br/>
/// <c>&lt;first two hex digits of the id&gt;/&lt;id&gt;.json</c> in it, for the taggregate's whole life.<br/>
/// A class whose folder is named by its GUID needs a mapping to a GUID of its own in its assembly's <see cref="IAssemblyTypeMapper"/>:<br/>
/// <c>map.Map&lt;VocabNote&gt;("&lt;a GUID of its own&gt;")</c>. The store declares the class's assembly to the type map itself. Without<br/>
/// a mapping, the store's first use throws, naming the class.</remarks>
public sealed class TaggregateFilesBuilder : ITaggregateClassesBuilder, IStorageDeclaration
{
   readonly TaggregateClassesBuilder _classes;
   readonly Func<IRootResolver, DirectoryInfo> _getFolder;
   readonly List<TaggregateClassFiles.Declaration> _classFiles = [];

   ///<summary>Declares the files of <paramref name="store"/>, in the folder <paramref name="getFolder"/> finds with the services it resolves from<br/>
   /// the container's root.</summary>
   internal TaggregateFilesBuilder(StoreDeclarations store, Func<IRootResolver, DirectoryInfo> getFolder)
   {
      _classes = new TaggregateClassesBuilder(store, "JSON files");
      _getFolder = getFolder;
   }

   ///<inheritdoc cref="ITaggregateClassesBuilder.Taggregate{TTaggregate,TSnapshot}(Func{TaggregateDependencies,ISnapshotable{TTaggregate,TSnapshot}})"/>
   ///<param name="createEmpty">Builds a new, empty instance of the class.</param>
   ///<param name="folder">The folder of the class's files, relative to the store's folder, such as <c>vocab</c>. Without it, the folder is named<br/>
   /// by the class's GUID: see <see cref="TaggregateFilesBuilder"/>.</param>
   public TaggregateFilesBuilder Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty, string? folder = null)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      var files = new TaggregateClassFiles.Declaration(typeof(TTaggregate), folder);
      _classes.Taggregate(createEmpty);
      _classFiles.Add(files);
      return this;
   }

   ///<inheritdoc cref="ITaggregateClassesBuilder.Taggregate{TTaggregate}(ComponentRegistration{TTaggregate})"/>
   ///<param name="registration">Builds new, empty instances of the class.</param>
   ///<param name="folder">The folder of the class's files, relative to the store's folder, such as <c>vocab</c>. Without it, the folder is named<br/>
   /// by the class's GUID: see <see cref="TaggregateFilesBuilder"/>.</param>
   public TaggregateFilesBuilder Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration, string? folder = null) where TTaggregate : class, ITaggregate
   {
      var files = new TaggregateClassFiles.Declaration(typeof(TTaggregate), folder);
      _classes.Taggregate(registration);
      _classFiles.Add(files);
      return this;
   }

   ///<inheritdoc cref="ITaggregateClassesBuilder.Index{TTaggregate,TKey}(Func{TTaggregate,IEnumerable{TKey}})"/>
   public TaggregateFilesBuilder Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) where TTaggregate : class, ITaggregate where TKey : notnull
   {
      _classes.Index(getKeys);
      return this;
   }

   ITaggregateClassesBuilder ITaggregateClassesBuilder.Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty) => Taggregate(createEmpty);
   ITaggregateClassesBuilder ITaggregateClassesBuilder.Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) => Taggregate(registration);
   ITaggregateClassesBuilder ITaggregateClassesBuilder.Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) => Index(getKeys);

   bool _usesInMemoryFileSystem;
   InMemoryFileSystem? _sharedFileSystem;

   ///<summary>Puts the files on an in-memory file system: what <see cref="TaggregateFilesBuilderTestingExtensions.UseInMemoryFileSystem(TaggregateFilesBuilder)"/> declares.</summary>
   internal TaggregateFilesBuilder UseInMemoryFileSystem()
   {
      State.Assert(!_usesInMemoryFileSystem, () => "The memory image state store's in-memory file system is declared twice.");
      _usesInMemoryFileSystem = true;
      return this;
   }

   ///<summary>Puts the files on <paramref name="sharedFileSystem"/>, the in-memory file system of a store composed in another container: what<br/>
   /// <see cref="TaggregateFilesBuilderTestingExtensions.UseInMemoryFileSystem(TaggregateFilesBuilder,IInMemoryFileSystem)"/> declares.</summary>
   internal TaggregateFilesBuilder UseInMemoryFileSystem(IInMemoryFileSystem sharedFileSystem)
   {
      Argument.Assert(sharedFileSystem is InMemoryFileSystem,
                      $"The memory image state store can't use {sharedFileSystem.GetType().FullName} as its in-memory file system. Pass the {nameof(IInMemoryFileSystem)} resolved from another store's container.");
      UseInMemoryFileSystem();
      _sharedFileSystem = (InMemoryFileSystem)sharedFileSystem;
      return this;
   }

   bool _allowsNonAtomicCommitsWithDatabase;

   ///<summary>Accepts that a unit of work that writes the files and a database doesn't commit the two atomically: a crash between<br/>
   /// their commits loses the files' change, or, in an endpoint with exactly-once delivery, delivers a tevent about a change that was<br/>
   /// lost, or counts a tessage as handled while its change was lost. Without it such a unit of work is rejected: see<br/>
   /// <see cref="MemoryImageStateStoreBuilder.StoreInJsonFiles"/>. So a store that also persists classes in the domain database needs it for a<br/>
   /// unit of work to change taggregates of both.</summary>
   ///<remarks>The files then commit when the unit of work commits, which is after the database has committed, whichever the database: each<br/>
   /// of Compze's connections commits as its transaction's decision. A failure committing them stops the process<br/>
   /// (<see cref="Environment.FailFast(string)"/>), since the transaction can no longer roll back by then.<br/>
   /// A database commit whose outcome is unknown, as when the connection breaks while it commits, leaves the transaction in doubt, and the<br/>
   /// files don't commit, though the database may have: the files then lose the change, as in a crash between the two commits.</remarks>
   ///<remarks><b>A power loss or a system crash can lose more than a crash of the process does.</b> The database flushes what it commits to the<br/>
   /// disk, and the store doesn't flush its files, so the files can lose their changes of the last moments before it, which the database holds<br/>
   /// its side of.</remarks>
   public TaggregateFilesBuilder AllowNonAtomicCommitsWithDatabase()
   {
      State.Assert(!_allowsNonAtomicCommitsWithDatabase, () => "That the files accept commits that aren't atomic with a database's is declared twice.");
      _allowsNonAtomicCommitsWithDatabase = true;
      return this;
   }

   ///<summary>The cache the files are loaded from, if a package of its own plugged one in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack.</summary>
   ILoadCacheFormat? _loadCache;

   ///<summary>Has the store load the files from <paramref name="cache"/>, reading only the files that changed since it was written.</summary>
   internal TaggregateFilesBuilder UseLoadCache(ILoadCacheFormat cache)
   {
      State.Assert(_loadCache == null, () => "A cache for loading the memory image state store's files is declared twice.");
      _loadCache = cache;
      return this;
   }

   ///<summary>Asserts also that no two classes share a folder.</summary>
   void IStorageDeclaration.AssertValid()
   {
      _classes.AssertValid(_loadCache);
      var overlapping = _classFiles.SelectMany(one => _classFiles.Where(other => other != one && one.HasOverlappingFolder(other)).Select(other => new[] { one, other })).FirstOrDefault();
      State.Assert(overlapping == null,
                   $"The files of {overlapping![0].TaggregateClass.FullName}, in \"{overlapping[0].Folder}\", and of {overlapping[1].TaggregateClass.FullName}, in \"{overlapping[1].Folder}\", share a folder. Each class's files need a folder of their own.");
   }

   ///<summary>Each class whose folder is named by its GUID.</summary>
   void IStorageDeclaration.RequireTypeMappings(IComponentRegistrar registrar)
   {
      foreach(var declared in _classes.Classes.Where(HasClassGuidFolder)) declared.RequireTypeMapping(registrar);

      bool HasClassGuidFolder(DeclaredTaggregateClass declared) => _classFiles.Single(it => it.TaggregateClass == declared.Class).UsesClassGuidFolder;
   }

   ///<summary>Registers <see cref="ITaggregateJsonFiles"/>, and the in-memory file system, if the files are on one, for the container to resolve.</summary>
   internal void RegisterServices(IComponentRegistrar registrar)
   {
      registrar.Register(Singleton.For<ITaggregateJsonFiles, TaggregateJsonFiles>()
                                  .CreatedBy((IRootResolver resolver, TaggregateSnapshotSerializer serializer, TaggregateInstantiator instantiator, ITypeMap typeMap) =>
                                                new TaggregateJsonFiles(_getFolder(resolver), _classFiles, typeMap, new SnapshotJson(serializer, _classes.CreateSnapshotableClasses(instantiator)))));
      if(_usesInMemoryFileSystem)
         registrar.Register(_sharedFileSystem is {} sharedFileSystem
                               ? Singleton.For<IInMemoryFileSystem, InMemoryFileSystem>().Instance(sharedFileSystem)
                               : Singleton.For<IInMemoryFileSystem, InMemoryFileSystem>().CreatedBy((TimeProvider clock) => new InMemoryFileSystem(clock)));
   }

   ITaggregateStorage IStorageDeclaration.CreateStorage(IRootResolver resolver, TaggregateInstantiator instantiator, WaitTimeout lockTimeout, LoadingThreads loadingThreads) =>
      new TaggregateFileStorage(resolver.Resolve<TaggregateJsonFiles>(),
                                _loadCache,
                                _usesInMemoryFileSystem ? resolver.Resolve<InMemoryFileSystem>() : FilesOnDisk.Instance,
                                _allowsNonAtomicCommitsWithDatabase,
                                lockTimeout,
                                loadingThreads);
}
