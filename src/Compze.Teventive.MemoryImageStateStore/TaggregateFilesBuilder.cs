using Compze.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private.Files;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.TypeIdentifiers;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares, for a memory image state store with its storage in files (<see cref="MemoryImageStateStoreBuilder.StoredInJsonFiles(DirectoryInfo,Action{TaggregateFilesBuilder})"/>),<br/>
/// the folder each taggregate class's files are in, and the options that apply to all of them.</summary>
///<remarks>Write the options for all the files first, before the folders, so that none reads as an option of the class declared<br/>
/// before it: <c>files => files.AcceptingNonAtomicCommitsWithADatabase().FolderOf&lt;VocabNote&gt;("vocab").FolderOf&lt;KanjiNote&gt;("kanji")</c>.<br/>
/// They are <see cref="AcceptingNonAtomicCommitsWithADatabase"/>, the file system in memory for specifications in the<br/>
/// Compze.Teventive.MemoryImageStateStore.Testing namespace (<see cref="TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory(TaggregateFilesBuilder)"/>), and a<br/>
/// cache a package of its own plugs in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's <c>StartingFromAMemoryPackCache()</c>.</remarks>
public sealed class TaggregateFilesBuilder
{
   readonly Dictionary<Type, FilesOfAClass.Declaration> _declarations = new();

   internal TaggregateFilesBuilder() {}

   ///<summary>Declares that the files of <typeparamref name="TTaggregate"/> are in <paramref name="folder"/>, a folder under the store's<br/>
   /// folder: by default, the folder named by the GUID that the <see cref="ITypeMap"/> maps the class to, such as<br/>
   /// <c>b9d058e1-dcf9-4657-9a1e-e4f38da826d0</c>, so that the class can be renamed or moved freely. Name the folder for files that people<br/>
   /// read by their paths, such as in version control: <c>FolderOf&lt;VocabNote&gt;("vocab")</c>. The file of each taggregate is<br/>
   /// <c>&lt;first two hex digits of the id&gt;/&lt;id&gt;.json</c> in it, for the taggregate's whole life.</summary>
   ///<remarks>A class whose folder is named by its GUID needs a mapping to a GUID of its own in its assembly's <see cref="IAssemblyTypeMapper"/>:<br/>
   /// <c>map.Map&lt;VocabNote&gt;("&lt;a GUID of its own&gt;")</c>. The store declares the class's assembly to the type map itself. Without<br/>
   /// a mapping, the store's first use throws, naming the class.</remarks>
   public TaggregateFilesBuilder FolderOf<TTaggregate>(string? folder = null) where TTaggregate : class, ITaggregate
   {
      State.Assert(!_declarations.ContainsKey(typeof(TTaggregate)), $"The files of {typeof(TTaggregate).FullName} are declared twice.");
      _declarations.Add(typeof(TTaggregate), new FilesOfAClass.Declaration(typeof(TTaggregate), folder));
      return this;
   }

   ///<summary>Puts the files on a file system in memory: what <see cref="TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory(TaggregateFilesBuilder)"/> declares.</summary>
   internal TaggregateFilesBuilder PutOnAFileSystemInMemory()
   {
      State.Assert(!IsOnAFileSystemInMemory, () => "That the files are on a file system in memory is declared twice.");
      IsOnAFileSystemInMemory = true;
      return this;
   }

   ///<summary>Puts the files on <paramref name="anotherContainers"/>, the file system in memory of a store composed in another container: what<br/>
   /// <see cref="TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory(TaggregateFilesBuilder,IFileSystemInMemory)"/> declares.</summary>
   internal TaggregateFilesBuilder PutOnAFileSystemInMemory(IFileSystemInMemory anotherContainers)
   {
      Argument.Assert(anotherContainers is FileSystemInMemory,
                      $"A {anotherContainers.GetType().FullName} is no file system in memory of a memory image state store: pass the {nameof(IFileSystemInMemory)} that another container, whose store's files are on a file system in memory, resolves.");
      PutOnAFileSystemInMemory();
      FileSystemInMemoryOfAnotherContainer = (FileSystemInMemory)anotherContainers;
      return this;
   }

   ///<summary>Whether <see cref="TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory(TaggregateFilesBuilder)"/>, or its overload, is declared.</summary>
   internal bool IsOnAFileSystemInMemory { get; private set; }

   ///<summary>The file system in memory of another container that the files are put on, if<br/>
   /// <see cref="TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory(TaggregateFilesBuilder,IFileSystemInMemory)"/> is declared.</summary>
   internal FileSystemInMemory? FileSystemInMemoryOfAnotherContainer { get; private set; }

   ///<summary>Accepts that a unit of work that writes the files and a database doesn't commit the two atomically: a crash between<br/>
   /// their commits loses the files' change, or, in an endpoint with exactly-once delivery, delivers a tevent about a change that was<br/>
   /// lost, or counts a tessage as handled while its change was lost. Without it such a unit of work is rejected: see<br/>
   /// <see cref="MemoryImageStateStoreBuilder.StoredInJsonFiles(DirectoryInfo,Action{TaggregateFilesBuilder})"/>.</summary>
   ///<remarks>The files then commit when the unit of work commits, which is after the database has committed, whichever the database: each<br/>
   /// of Compze's connections commits as its transaction's decision. A failure committing them stops the process<br/>
   /// (<see cref="Environment.FailFast(string)"/>), since the transaction can no longer roll back by then.<br/>
   /// A database commit whose outcome is unknown, as when the connection breaks while it commits, leaves the transaction in doubt, and the<br/>
   /// files don't commit, though the database may have: the files then lose the change, as in a crash between the two commits.</remarks>
   public TaggregateFilesBuilder AcceptingNonAtomicCommitsWithADatabase()
   {
      State.Assert(!IsAcceptingNonAtomicCommitsWithADatabase, () => "That the files accept commits that aren't atomic with a database's is declared twice.");
      IsAcceptingNonAtomicCommitsWithADatabase = true;
      return this;
   }

   ///<summary>Whether <see cref="AcceptingNonAtomicCommitsWithADatabase"/> is declared.</summary>
   internal bool IsAcceptingNonAtomicCommitsWithADatabase { get; private set; }

   internal IReadOnlyCollection<FilesOfAClass.Declaration> Declarations => _declarations.Values;

   ///<summary>The cache the store starts from, if a package of its own plugged one in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack.</summary>
   internal ILoadCacheFormat? LoadCache { get; private set; }

   ///<summary>Has the store start from <paramref name="cache"/>, reading only the files that changed since it was written.</summary>
   internal TaggregateFilesBuilder StartFrom(ILoadCacheFormat cache)
   {
      State.Assert(LoadCache == null, () => "A cache for the store's start is declared twice.");
      LoadCache = cache;
      return this;
   }
}
