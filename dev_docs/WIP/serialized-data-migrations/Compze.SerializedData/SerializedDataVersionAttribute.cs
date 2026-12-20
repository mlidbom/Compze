namespace Compze.SerializedData;

///<summary>Declares the serialized data version of an assembly: a number its developers increase each time they change how the assembly's<br/>
/// types are serialized in a way that previously serialized data doesn't match, such as renaming a member whose values are stored.<br/>
/// <c>[assembly: SerializedDataVersion(14)]</c></summary>
///<remarks>Each such change is declared where it is made, with the version it was made in: <see cref="RenamedFromAttribute"/> on a<br/>
/// renamed member, <see cref="RemovedMemberAttribute"/> on a type that a member was removed from.</remarks>
///<remarks>A domain database records the version of each assembly that all serialized data in it is at. A container uses a database<br/>
/// only when it is at the versions that the container's build declares, of the assemblies that the container maps types of. It refuses<br/>
/// any other database as it first uses it, with a message that says which versions the database and the build are at.</remarks>
///<remarks><see cref="ISerializedDataMigrator"/> migrates a database to the build's versions: it reads the stored data as the<br/>
/// declarations say it was serialized at the database's versions, rewrites it as the types are now, and records the build's versions.<br/>
/// When a container serializes, a valid declaration is ignored, and an invalid one, such as one of a later version than its assembly<br/>
/// declares, is refused. The declarations are deleted from the code once every database the application uses has been migrated: see<br/>
/// <see cref="MinimumSupportedVersion"/>.</remarks>
///<remarks>An assembly that declares no version is at version 0.</remarks>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SerializedDataVersionAttribute : Attribute
{
   //review-naming: SerializedDataVersionAttribute, Magnus's own first word for it, and its MinimumSupportedVersion.

   ///<summary>Declares that the assembly's serialized data is at <paramref name="version"/>.</summary>
   public SerializedDataVersionAttribute(int version) => Version = version;

   ///<summary>The version of the assembly's serialized data: the latest version that any change in the assembly is declared in.</summary>
   public int Version { get; }

   ///<summary>The oldest version of the assembly's serialized data that this build can migrate from, 0 unless set:<br/>
   /// <c>[assembly: SerializedDataVersion(14, MinimumSupportedVersion = 12)]</c>.</summary>
   ///<remarks>Increase it to a version once every database the application uses has been migrated to that version or a later one. The<br/>
   /// declarations of the changes made in that version, and in every earlier one, are then unused, and are deleted from the code.</remarks>
   ///<remarks>A migration refuses a database that is at an earlier version, with a message that says which version the database is at.<br/>
   /// An earlier build, which still has those declarations, has to migrate the database first.</remarks>
   public int MinimumSupportedVersion { get; init; }
}
