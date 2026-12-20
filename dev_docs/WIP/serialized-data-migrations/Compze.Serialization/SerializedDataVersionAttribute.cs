namespace Compze.Serialization;

///<summary>Declares an assembly's serialized data version: a number its developers raise each time they change how its types are<br/>
/// serialized so that what was serialized before no longer fits, as when they rename a member whose values are stored.<br/>
/// <c>[assembly: SerializedDataVersion(14)]</c></summary>
///<remarks>Each such change is declared where it is made, with the version it was made in: a renamed member with<br/>
/// <see cref="RenamedFromAttribute"/>, a removed one with <see cref="RemovedMemberAttribute"/>. With the declarations, Compze's<br/>
/// serializer reads what every version from <see cref="MigratesFrom"/> on serialized. For data of a version, a change declared in a<br/>
/// later version has not been made yet, and a change declared in that version or an earlier one has, so that its declaration is ignored.</remarks>
///<remarks>So a build that holds a change runs on what earlier builds stored, with no conversion made first. Compze migrates what is<br/>
/// stored to the build's version, and once nothing stored is of an earlier version than a declaration's, the declaration does nothing,<br/>
/// and is deleted from the code.</remarks>
///<remarks>An assembly that declares no version is at version 0.</remarks>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SerializedDataVersionAttribute : Attribute
{
   //review-naming: SerializedDataVersionAttribute, Magnus's own first word for it, and its MigratesFrom.

   ///<summary>Declares that the assembly's serialized data is at <paramref name="version"/>.</summary>
   public SerializedDataVersionAttribute(int version) => Version = version;

   ///<summary>The assembly's serialized data version: the latest version any change in the assembly is declared in.</summary>
   public int Version { get; }

   ///<summary>The earliest version whose serialized data this build still reads and migrates, 0 unless set:<br/>
   /// <c>[assembly: SerializedDataVersion(14, MigratesFrom = 12)]</c>.</summary>
   ///<remarks>Raise it to a version once everything the application stores has been migrated to that version or a later one. The<br/>
   /// declarations of the changes made in it, and in every earlier version, are then dead, and are deleted from the code.<br/>
   /// A build refuses data of a version earlier than this, saying which version it is of: a build that still migrates from that version<br/>
   /// migrates it first.</remarks>
   public int MigratesFrom { get; init; }
}
