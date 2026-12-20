using Compze.Abstractions;
using Compze.Contracts;
using Compze.SystemBX;
using Compze.TypeIdentifiers;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>Where a memory image state store kept in files keeps the taggregates of one class: the class's folder, and the file of each taggregate<br/>
/// in it, which its id gives.</summary>
sealed class FilesOfAClass
{
   const string FileExtension = ".json";

   FilesOfAClass(Type taggregateClass, DirectoryInfo folder, string relativeFolder)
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
   internal string FileOf(EntityId id) => Path.GetFullPath(Path.Combine(Folder.FullName, id.Value.ToString("N")[..2], $"{id.Value}{FileExtension}"));

   ///<summary>The taggregate whose file <paramref name="fullPath"/> is, or null when it is no taggregate's file of the class: the id its<br/>
   /// name gives, if <see cref="FileOf"/> gives that id's file as <paramref name="fullPath"/>, ignoring case, so that the layout is<br/>
   /// written once, in <see cref="FileOf"/>. A name that is the empty id is no taggregate's: no taggregate has that id.</summary>
   internal TaggregateOfAFile? TaggregateWhoseFileIs(string fullPath) =>
      Guid.TryParse(Path.GetFileNameWithoutExtension(fullPath), out var id)
   && id != Guid.Empty
   && FileOf(new EntityId(id)).EqualsOrdinalIgnoreCase(fullPath)
         ? new TaggregateOfAFile(TaggregateClass, new EntityId(id))
         : null;

   ///<summary>Every file of the class: each .json file under its folder, at any depth, as <paramref name="files"/> hold them now, with<br/>
   /// the length and last write time that listing the folder gives without opening the files.</summary>
   ///<remarks>Asks by the folder's path: a <see cref="DirectoryInfo"/> keeps what it first learned of the folder, so the folder a<br/>
   /// commit created after the store's first load would stay missing to it.</remarks>
   internal IReadOnlyList<ListedFile> Files(IFileSystem files) =>
      files.FolderExists(Folder.FullName)
         ? [..files.FilesIn(Folder.FullName, includingSubfolders: true).Where(it => it.FullPath.EndsWithOrdinalIgnoreCase(FileExtension))]
         : [];

   ///<summary>The files of one class as <see cref="TaggregateFilesBuilder.FolderOf{TTaggregate}"/> declares them, before the store's folder is known.</summary>
   internal sealed class Declaration
   {
      const string StoresOwnFolderName = TaggregateJsonFiles.OwnFolderName;

      ///<summary>The files of <paramref name="taggregateClass"/>, in <paramref name="folder"/>, or, without one, in the folder named by the<br/>
      /// GUID the type map maps the class to.</summary>
      internal Declaration(Type taggregateClass, string? folder)
      {
         TaggregateClass = taggregateClass;
         if(folder == null) return;
         Argument.Assert(IsAFolderUnderTheStoresFolder(folder),
                         $"The folder of {taggregateClass.FullName}'s files, \"{folder}\", must be a relative path to a folder under the store's folder, and not {StoresOwnFolderName}, the store's own.");
         Folder = Path.TrimEndingDirectorySeparator(folder.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar));
      }

      internal Type TaggregateClass { get; }

      ///<summary>The folder declared, relative to the store's folder, with the platform's separators: null for the folder named by the class's GUID.</summary>
      internal string? Folder { get; }

      ///<summary>Whether the class's folder is named by the GUID the type map maps the class to.</summary>
      internal bool IsInAFolderNamedByTheGuidOfItsClass => Folder == null;

      ///<summary>Whether <paramref name="other"/>'s folder is this one's, or one is inside the other: either way loading one class's<br/>
      /// folder would read the other's files. A folder named by a class's GUID is that class's alone.</summary>
      internal bool SharesFilesWith(Declaration other) =>
         Folder is {} mine && other.Folder is {} theirs && (IsTheSameOrInside(mine, theirs) || IsTheSameOrInside(theirs, mine));

      ///<summary>The class's files under <paramref name="storesFolder"/>, the full path of the store's folder, in the folder declared, or in the<br/>
      /// one named by the GUID <paramref name="typeMap"/> maps the class to.</summary>
      internal FilesOfAClass In(string storesFolder, ITypeMap typeMap)
      {
         var folder = Folder ?? TheGuidOfTheClassIn(typeMap);
         return new(TaggregateClass, new DirectoryInfo(Path.Combine(storesFolder, folder)), folder);
      }

      ///<summary>The GUID <paramref name="typeMap"/> maps the class to, in the form <c>b9d058e1-dcf9-4657-9a1e-e4f38da826d0</c>.</summary>
      string TheGuidOfTheClassIn(ITypeMap typeMap)
      {
         State.Assert(typeMap.TypesMappedToAGuidOfTheirOwn.Contains(TaggregateClass),
                      $"The memory image state store persists {TaggregateClass.FullName} in files, in a folder named by the GUID the type map maps the class to, and the type map maps it to none of its own. Map it, as your other types are mapped: map.Map<{TaggregateClass.Name}>(\"<a GUID of its own>\"). Or name its folder: FolderOf<{TaggregateClass.Name}>(\"<its folder>\").");
         //todo:compze: Compze.TypeIdentifiers' TypeId gives no GUID of a type mapped to one of its own, so this reads it from the TypeId's
         //   canonical string, "<GUID>, 0" for such a type. Take it from the TypeId once it gives it.
         var typeId = typeMap.GetId(TaggregateClass).CanonicalString;
         return Guid.Parse(typeId[..typeId.IndexOf(',', StringComparison.Ordinal)]).ToString();
      }

      static bool IsTheSameOrInside(string folder, string other) =>
         folder.EqualsOrdinalIgnoreCase(other) || folder.StartsWithOrdinalIgnoreCase(other + Path.DirectorySeparatorChar);

      static bool IsAFolderUnderTheStoresFolder(string folder)
      {
         if(string.IsNullOrWhiteSpace(folder) || Path.IsPathRooted(folder)) return false;
         var segments = folder.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
         return segments.Length > 0 && segments.All(it => it is not ("." or "..")) && !segments[0].EqualsOrdinalIgnoreCase(StoresOwnFolderName);
      }
   }
}
