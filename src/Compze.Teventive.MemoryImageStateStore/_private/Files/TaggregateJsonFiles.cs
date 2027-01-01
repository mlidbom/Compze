using System.Text;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.Taggregates._internal;
using Compze.TypeIdentifiers;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>The layout and contents of a memory image state store's JSON files. The storage writes and reads by it, and the container<br/>
/// resolves it as <see cref="ITaggregateJsonFiles"/>.</summary>
sealed class TaggregateJsonFiles : ITaggregateJsonFiles
{
   ///<summary>The store's metadata folder under its folder, for the journals of its commits, its temporary files and the caches of a<br/>
   /// <see cref="ILoadCacheFormat"/>: no class's folder can be in it.</summary>
   internal const string MetadataFolderName = ".state-store";

   readonly IReadOnlyDictionary<Type, TaggregateClassFiles> _classes;

   ///<summary>The store in <paramref name="folder"/>, whose files are laid out as <paramref name="declarations"/> declare, with the folders<br/>
   /// declared by no name named by the GUIDs <paramref name="typeMap"/> maps their classes to, and hold the JSON <paramref name="snapshots"/> writes,<br/>
   /// with each taggregate's version.</summary>
   internal TaggregateJsonFiles(DirectoryInfo folder, IEnumerable<TaggregateClassFiles.Declaration> declarations, ITypeMap typeMap, SnapshotJson snapshots)
   {
      Folder = Path.GetFullPath(folder.FullName);
      MetadataFolder = Path.Combine(Folder, MetadataFolderName);
      _classes = declarations.Select(it => it.CreateClassFiles(Folder, typeMap)).ToDictionary(it => it.TaggregateClass);
      Snapshots = snapshots;
   }

   ///<summary>The full path of the store's folder.</summary>
   internal string Folder { get; }

   ///<summary>The full path of the store's metadata folder, <see cref="MetadataFolderName"/> under its folder.</summary>
   internal string MetadataFolder { get; }

   ///<summary>The format of the snapshots the files hold.</summary>
   internal SnapshotJson Snapshots { get; }

   internal IReadOnlyCollection<TaggregateClassFiles> Classes => [.._classes.Values];

   ///<summary>The files of <paramref name="taggregateClass"/>, which the store persists.</summary>
   internal TaggregateClassFiles GetClassFiles(Type taggregateClass) => _classes[taggregateClass];

   public string GetPath<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate => GetPath(typeof(TTaggregate), id);

   public string GetPath(ITaggregate taggregate) => GetPath(taggregate.GetType(), taggregate.Id);

   public string GetFileText(ITaggregate taggregate)
   {
      var declared = Snapshots.GetDeclaredClass(taggregate.GetType());
      return Encoding.UTF8.GetString(Serialize(new TaggregateSnapshot(declared.Class, taggregate.Id, taggregate.Version, declared.TakeSnapshot(taggregate))));
   }

   public ITaggregate DeserializeTaggregate(Type taggregateClass, string text)
   {
      var declared = Snapshots.GetDeclaredClass(taggregateClass);
      var content = TaggregateFileContent.Parse(Encoding.UTF8.GetBytes(text));
      return declared.Restore(content.Version, DeserializeSnapshot(content, declared));
   }

   ///<summary>The bytes of the file that holds <paramref name="snapshot"/>, with its taggregate's version.</summary>
   internal byte[] Serialize(TaggregateSnapshot snapshot)
   {
      var json = Snapshots.SerializeToUtf8(snapshot.TaggregateClass, snapshot.Snapshot);
      State.Assert(TaggregateFileContent.CanHold(json),
                   $"The memory image state store can't store a {snapshot.TaggregateClass.FullName} in a JSON file: its snapshot, a {snapshot.Snapshot.GetType().FullName}, isn't serialized as a JSON object, so the file has no place for the taggregate's version. Give the class a snapshot type with members.");
      return new TaggregateFileContent(snapshot.Version, json).ToBytes();
   }

   ///<summary>The snapshot of a <paramref name="taggregateClass"/> that a file with <paramref name="content"/> holds.</summary>
   internal object DeserializeSnapshot(TaggregateFileContent content, SnapshotableTaggregateClass taggregateClass) =>
      Snapshots.DeserializeFromUtf8(content.SnapshotJson.Span, taggregateClass) ?? throw new InvalidDataException("The file holds null.");

   ///<summary>The full path of the file of the <paramref name="taggregateClass"/> <paramref name="id"/>. Throws, naming<br/>
   /// <paramref name="taggregateClass"/> and the classes the store persists in files, if <paramref name="taggregateClass"/> is none of them.</summary>
   string GetPath(Type taggregateClass, EntityId id)
   {
      Argument.Assert(_classes.ContainsKey(taggregateClass),
                      $"The memory image state store persists no {taggregateClass.FullName} in JSON files, so it has no file of one: it persists {string.Join(", ", _classes.Keys.Select(it => it.FullName))}.");
      return GetClassFiles(taggregateClass).GetPath(id);
   }

   public TaggregateFileIdentity? FindTaggregate(string path)
   {
      Argument.Assert(Path.IsPathFullyQualified(path),
                      $"\"{path}\" is not a full path. Combine a path relative to a folder, such as one version control gives relative to a checkout, with the folder first.");
      var fullPath = Path.GetFullPath(path);
      return _classes.Values.Select(it => it.FindTaggregate(fullPath)).OfType<TaggregateFileIdentity>().SingleOrDefault();
   }
}
