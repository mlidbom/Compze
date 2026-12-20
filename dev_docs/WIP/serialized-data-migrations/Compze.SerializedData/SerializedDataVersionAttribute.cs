namespace Compze.SerializedData;

///<summary>Declares the serialized data version of an assembly: a number its developers increase each time they change how the assembly's<br/>
/// types are serialized in a way that previously serialized data doesn't match, such as renaming a member whose values are stored.<br/>
/// <c>[assembly: SerializedDataVersion(14)]</c></summary>
///<remarks>Each such change is declared where it is made, with the version it was made in: <see cref="RenamedFromAttribute"/> on a<br/>
/// renamed member, <see cref="RemovedMemberAttribute"/> on a type that a member was removed from.</remarks>
///<remarks>A domain database records the version of each assembly that all serialized data in it is at. A container that uses the<br/>
/// database serializes at those versions. A change declared in a later version is not applied yet: the member is read and written as it<br/>
/// was before the change. A change declared in a recorded version, or an earlier one, has been applied: its declaration is ignored.<br/>
/// So a new build runs on a database that has not been migrated yet.</remarks>
///<remarks><see cref="ISerializedDataMigrator"/> migrates a database: it rewrites all serialized data in it at the versions the build<br/>
/// declares, and records those versions. From then on the declarations of those versions are ignored, and are deleted from the code once<br/>
/// every database the application uses has been migrated: see <see cref="MinimumSupportedVersion"/>.</remarks>
///<remarks>An assembly that declares no version is at version 0.</remarks>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class SerializedDataVersionAttribute : Attribute
{
   //review-naming: SerializedDataVersionAttribute, Magnus's own first word for it, and its MinimumSupportedVersion.

   ///<summary>Declares that the assembly's serialized data is at <paramref name="version"/>.</summary>
   public SerializedDataVersionAttribute(int version) => Version = version;

   ///<summary>The version of the assembly's serialized data: the latest version that any change in the assembly is declared in.</summary>
   public int Version { get; }

   ///<summary>The oldest version of the assembly's serialized data that this build supports, 0 unless set:<br/>
   /// <c>[assembly: SerializedDataVersion(14, MinimumSupportedVersion = 12)]</c>.</summary>
   ///<remarks>Increase it to a version once every database the application uses has been migrated to that version or a later one. The<br/>
   /// declarations of the changes made in that version, and in every earlier one, are then unused, and are deleted from the code.</remarks>
   ///<remarks>A container refuses to use a database that is at an earlier version, with a message that says which version the database is<br/>
   /// at. An earlier build, which still supports that version, has to migrate the database first.</remarks>
   public int MinimumSupportedVersion { get; init; }
}
