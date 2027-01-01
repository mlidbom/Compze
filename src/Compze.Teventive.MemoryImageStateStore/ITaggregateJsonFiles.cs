using Compze.Abstractions;
using Compze.Internals.Serialization;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>The JSON files of a memory image state store composed with<br/>
/// <see cref="MemoryImageStateStoreBuilder.StoreInJsonFiles"/>:<br/>
/// the path and text of the file of each taggregate it persists there. Resolved from the container when the store persists classes<br/>
/// in JSON files, on the disk or on an in-memory file system.</summary>
///<remarks>It knows only the classes the store persists in files: for one it persists in the domain database, it throws, as for one the<br/>
/// store doesn't persist.</remarks>
///<remarks>The files are the consumer's artifact as much as the store's: JSON, so that they can be read, diffed and tracked in version<br/>
/// control. This is how code around them, such as a view of what version control lists as changed, finds its way between files and<br/>
/// taggregates without knowing the layout.<br/>
/// Paths are full paths, as strings, since the files on an in-memory file system aren't on the disk, and are compared ignoring case,<br/>
/// as on Windows, as the store compares them.</remarks>
public interface ITaggregateJsonFiles
{
   ///<summary>The full path of the file of the <typeparamref name="TTaggregate"/> <paramref name="id"/>, whether it exists yet or not.<br/>
   /// Throws if the store persists no <typeparamref name="TTaggregate"/> in files.</summary>
   string GetPath<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate;

   ///<summary>The full path of the file of <paramref name="taggregate"/>, whether it exists yet or not: the path<br/>
   /// <see cref="GetPath{TTaggregate}"/> gives for its class at runtime and its <see cref="IEntity.Id"/>.<br/>
   /// For code that holds taggregates of several classes through a type they share, such as a base class of theirs, and so can't<br/>
   /// name the class: it needs no switch over the classes the store persists.<br/>
   /// Throws if the store persists no taggregate of <paramref name="taggregate"/>'s own class in files. The store persists exactly the classes<br/>
   /// declared for it, so an instance of a class derived from a class the store persists throws too.</summary>
   string GetPath(ITaggregate taggregate);

   ///<summary>The text the store would write for the current state and version of <paramref name="taggregate"/>, using its registered serializer.<br/>
   /// Encoding the result as UTF-8 gives the exact file bytes. The file need not exist.</summary>
   string GetFileText(ITaggregate taggregate);

   ///<summary>Restores a new instance of <paramref name="taggregateClass"/> from <paramref name="text"/>, at the version the text holds, using the<br/>
   /// store's serializer and its factory for that class. The class can come from <see cref="TaggregateFileIdentity.Class"/> when reading a version from source control.<br/>
   /// Reading the text leaves the store and its files untouched.</summary>
   ///<remarks>The same snapshot rules apply as when loading a file, including <see cref="RemovedMembersAttribute"/> for members<br/>
   /// removed since the text was written. Both this and <see cref="GetFileText"/> require a class the store is declared to persist in files.</remarks>
   ITaggregate DeserializeTaggregate(Type taggregateClass, string text);

   ///<summary>The taggregate whose file <paramref name="path"/> is, or null when it is no taggregate's file: a path outside the folders<br/>
   /// of the store's classes, the store's own files under <c>.state-store</c>, or anything but a taggregate's .json file.</summary>
   ///<remarks>It reads only the path, not the file, so it returns a result for a file that is gone, such as one version control lists as<br/>
   /// deleted, and for one the store doesn't hold yet, such as one a checkout added before a load.<br/>
   /// <paramref name="path"/> must be a full path: a relative one throws, rather than being read against the process's current folder.<br/>
   /// Combine a path that version control gives relative to a checkout with the checkout's folder first. Forward slashes are read as<br/>
   /// <see cref="Path.GetFullPath(string)"/> reads them.</remarks>
   TaggregateFileIdentity? FindTaggregate(string path);
}
