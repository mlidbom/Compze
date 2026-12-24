using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.SystemBX;
using Compze.TypeIdentifiers;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>The folder in which the store persists one taggregate class and the path of each taggregate's JSON file.</summary>
sealed class TaggregateClassFiles
{
   const string FileExtension = ".json";

   TaggregateClassFiles(Type taggregateClass, DirectoryInfo folder, string relativeFolder)
   {
      TaggregateClass = taggregateClass;
      Folder = folder;
      RelativeFolder = relativeFolder;
   }

   ///<summary>The class whose files these are: a taggregate is of this exact class, never of a subclass of it.</summary>
   internal Type TaggregateClass { get; }

   DirectoryInfo Folder { get; }

   ///<summary>The class's folder, relative to the store's folder, as it is declared.</summary>
   internal string RelativeFolder { get; }

   ///<summary>The full path of the file of the taggregate <paramref name="id"/>: <c>&lt;first two hex digits of the id&gt;/&lt;id&gt;.json</c><br/>
   /// under the class's folder, so that no folder holds more than a few thousand files of a store with hundreds of thousands.</summary>
   internal string GetPath(EntityId id) => Path.GetFullPath(Path.Combine(Folder.FullName, id.Value.ToString("N")[..2], $"{id.Value}{FileExtension}"));

   ///<summary>The taggregate whose file <paramref name="fullPath"/> is, or null when it is no taggregate's file of the class: the id its<br/>
   /// name gives, if <see cref="GetPath"/> gives that id's file as <paramref name="fullPath"/>, ignoring case, so that the layout is<br/>
   /// written once, in <see cref="GetPath"/>. A name that is the empty id is no taggregate's: no taggregate has that id.</summary>
   internal TaggregateFileIdentity? FindTaggregate(string fullPath) =>
      Guid.TryParse(Path.GetFileNameWithoutExtension(fullPath), out var id)
   && id != Guid.Empty
   && GetPath(new EntityId(id)).EqualsOrdinalIgnoreCase(fullPath)
         ? new TaggregateFileIdentity(TaggregateClass, new EntityId(id))
         : null;

   ///<summary>Every file of the class: each .json file under its folder, at any depth, as <paramref name="files"/> hold them now, with<br/>
   /// the length and last write time that listing the folder gives without opening the files.</summary>
   ///<remarks>Queries the path because <see cref="DirectoryInfo"/> caches folder information. A commit can create the<br/>
   /// folder after the initial load.</remarks>
   internal IReadOnlyList<ListedFile> GetFiles(IFileSystem files) =>
      files.FolderExists(Folder.FullName)
         ? [..files.GetFiles(Folder.FullName, includeSubfolders: true).Where(it => it.FullPath.EndsWithOrdinalIgnoreCase(FileExtension))]
         : [];

   ///<summary>The files of one class as <see cref="TaggregateFilesBuilder.UseFolder{TTaggregate}"/> declares them, before the store's folder is known.</summary>
   internal sealed class Declaration
   {
      const string ReservedFolderName = TaggregateJsonFiles.MetadataFolderName;

      ///<summary>The files of <paramref name="taggregateClass"/>, in <paramref name="folder"/>, or, without one, in the folder named by the<br/>
      /// GUID the type map maps the class to.</summary>
      internal Declaration(Type taggregateClass, string? folder)
      {
         TaggregateClass = taggregateClass;
         if(folder == null) return;
         Argument.Assert(IsValidClassSubfolder(folder),
                         $"The folder of {taggregateClass.FullName}'s files, \"{folder}\", must be a relative path to a folder under the store's folder, and not {ReservedFolderName}, the store's own.");
         Folder = Path.TrimEndingDirectorySeparator(folder.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar));
      }

      internal Type TaggregateClass { get; }

      ///<summary>The folder declared, relative to the store's folder, with the platform's separators: null for the folder named by the class's GUID.</summary>
      internal string? Folder { get; }

      ///<summary>Whether the class's folder is named by the GUID the type map maps the class to.</summary>
      internal bool UsesClassGuidFolder => Folder == null;

      ///<summary>Whether <paramref name="other"/>'s folder is this one's, or one is inside the other: either way loading one class's<br/>
      /// folder would read the other's files. A folder named by a class's GUID is that class's alone.</summary>
      internal bool HasOverlappingFolder(Declaration other) =>
         Folder is {} folder && other.Folder is {} otherFolder && (IsSameOrDescendant(folder, otherFolder) || IsSameOrDescendant(otherFolder, folder));

      ///<summary>The class's files under <paramref name="storeFolder"/>, the full path of the store's folder, in the folder declared, or in the<br/>
      /// one named by the GUID <paramref name="typeMap"/> maps the class to.</summary>
      internal TaggregateClassFiles CreateClassFiles(string storeFolder, ITypeMap typeMap)
      {
         var folder = Folder ?? GetClassGuidFolderName(typeMap);
         return new(TaggregateClass, new DirectoryInfo(Path.Combine(storeFolder, folder)), folder);
      }

      ///<summary>The GUID <paramref name="typeMap"/> maps the class to, in the form <c>b9d058e1-dcf9-4657-9a1e-e4f38da826d0</c>.</summary>
      string GetClassGuidFolderName(ITypeMap typeMap)
      {
         var guid = typeMap.TryGetId(TaggregateClass, out var typeId) ? typeId.Guid : null;
         State.Assert(guid.HasValue,
                      $"The memory image state store persists {TaggregateClass.FullName} in files, in a folder named by the GUID the type map maps the class to, and the type map maps it to none of its own. Map it, as your other types are mapped: map.Map<{TaggregateClass.Name}>(\"<a GUID of its own>\"). Or name its folder: UseFolder<{TaggregateClass.Name}>(\"<its folder>\").");
         return guid.Value.ToString();
      }

      static bool IsSameOrDescendant(string folder, string other) =>
         folder.EqualsOrdinalIgnoreCase(other) || folder.StartsWithOrdinalIgnoreCase(other + Path.DirectorySeparatorChar);

      static bool IsValidClassSubfolder(string folder)
      {
         if(string.IsNullOrWhiteSpace(folder) || Path.IsPathRooted(folder)) return false;
         var segments = folder.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
         return segments.Length > 0 && segments.All(it => it is not ("." or "..")) && !segments[0].EqualsOrdinalIgnoreCase(ReservedFolderName);
      }
   }
}
