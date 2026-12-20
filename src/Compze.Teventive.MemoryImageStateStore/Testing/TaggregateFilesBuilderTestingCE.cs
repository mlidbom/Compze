namespace Compze.Teventive.MemoryImageStateStore.Testing;

///<summary>Puts the files of a memory image state store with its storage in files on a file system in memory, for specifications:<br/>
/// <c>files =&gt; files.OnAFileSystemInMemory().FolderOf&lt;VocabNote&gt;("vocab")</c>. Seen only where this namespace is imported.</summary>
public static class TaggregateFilesBuilderTestingCE
{
   extension(TaggregateFilesBuilder @this)
   {
      ///<summary>Puts the files on a file system in memory instead of on the disk, for specifications: the store works as it does on<br/>
      /// the disk, with the same layout, the same serializer, the journal and any cache, and touches no file on the disk. The<br/>
      /// folder the store is composed with is then only where the files' paths begin. A specification reads and changes the files<br/>
      /// through <see cref="IFileSystemInMemory"/>, which the container then resolves, and finds a taggregate's file through<br/>
      /// <see cref="ITaggregateJsonFiles"/>, as on the disk.</summary>
      ///<remarks>The file system lives as long as the container, one for each container: a second container is a second store with<br/>
      /// files of its own, unless it is composed on this one's with <see cref="OnAFileSystemInMemory(TaggregateFilesBuilder,IFileSystemInMemory)"/>.</remarks>
      public TaggregateFilesBuilder OnAFileSystemInMemory() => @this.PutOnAFileSystemInMemory();

      ///<summary>Puts the files on <paramref name="files"/>, the file system in memory of a store composed in another container, for a<br/>
      /// specification to start a store again on the same files, as the next start of an application does:<br/>
      /// <c>files =&gt; files.OnAFileSystemInMemory(earlier.RootResolver.Resolve&lt;IFileSystemInMemory&gt;()).FolderOf&lt;VocabNote&gt;("vocab")</c>.</summary>
      ///<remarks>Dispose the other container first, as a process that ends does; or leave it open, as a process that crashed leaves its store,<br/>
      /// and use it no more: on a file system in memory, nothing prevents the two stores from both using the files. To start as after a power<br/>
      /// loss or a system crash, call <see cref="IFileSystemInMemory.RestartTheMachine"/> first.</remarks>
      public TaggregateFilesBuilder OnAFileSystemInMemory(IFileSystemInMemory files)
      {
         //review-naming: an overload of OnAFileSystemInMemory, taking another container's file system in memory as files.
         return @this.PutOnAFileSystemInMemory(files);
      }
   }
}
