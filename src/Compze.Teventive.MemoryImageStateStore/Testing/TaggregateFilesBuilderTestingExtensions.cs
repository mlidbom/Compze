namespace Compze.Teventive.MemoryImageStateStore.Testing;

///<summary>Configures an in-memory file system for specifications of a memory image state store.<br/>
/// <c>files =&gt; files.UseInMemoryFileSystem().Taggregate(dependencies =&gt; new VocabNote(dependencies), folder: "vocab")</c></summary>
public static class TaggregateFilesBuilderTestingExtensions
{
   extension(TaggregateFilesBuilder @this)
   {
      ///<summary>Puts the files on an in-memory file system instead of on the disk, for specifications: the store works as it does on<br/>
      /// the disk, with the same layout, the same serializer, the journal and any cache, and touches no file on the disk. The<br/>
      /// folder the store is composed with is then only where the files' paths begin. A specification reads and changes the files<br/>
      /// through <see cref="IInMemoryFileSystem"/>, which the container then resolves, and finds a taggregate's file through<br/>
      /// <see cref="ITaggregateJsonFiles"/>, as on the disk.</summary>
      ///<remarks>The file system lives as long as the container, one for each container: a second container is a second store with<br/>
      /// files of its own, unless it is composed on this one's with <see cref="TaggregateFilesBuilderTestingExtensions.UseInMemoryFileSystem(TaggregateFilesBuilder,IInMemoryFileSystem)"/>.</remarks>
      public TaggregateFilesBuilder UseInMemoryFileSystem() => @this.UseInMemoryFileSystem();

      ///<summary>Puts the files on <paramref name="fileSystem"/>, the in-memory file system of a store composed in another container, for a<br/>
      /// specification to start a store again on the same files, as the next start of an application does:<br/>
      /// <c>files =&gt; files.UseInMemoryFileSystem(earlier.RootResolver.Resolve&lt;IInMemoryFileSystem&gt;()).Taggregate(...)</c>.</summary>
      ///<remarks>Dispose the other container first, as a process that ends does; or leave it open, as a process that crashed leaves its store,<br/>
      /// and use it no more: on an in-memory file system, nothing prevents the two stores from both using the files. To start as after a power<br/>
      /// loss or a system crash, call <see cref="IInMemoryFileSystem.RestartMachine"/> first.</remarks>
      public TaggregateFilesBuilder UseInMemoryFileSystem(IInMemoryFileSystem fileSystem) => @this.UseInMemoryFileSystem(fileSystem);
   }
}
