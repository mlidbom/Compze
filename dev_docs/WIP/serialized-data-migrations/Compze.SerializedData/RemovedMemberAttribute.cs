namespace Compze.SerializedData;

///<summary>Declares that a member was removed from a type in a version of its assembly's serialized data: before <see cref="Version"/>,<br/>
/// the type's values were serialized with a member named <see cref="Name"/>.<br/>
/// <c>[RemovedMember("Discount", version: 14)] public class OrderSnapshot { … }</c></summary>
///<remarks>Compze's serializer reads strictly: serialized data with a member that the type doesn't have fails to read, with a message that<br/>
/// says which member, so that no value is lost silently. A migration skips the removed member in data that was stored at a version before<br/>
/// <see cref="Version"/>, and rewrites the data without it: see <see cref="ISerializedDataMigrator"/>. When a container serializes,<br/>
/// a valid declaration is ignored, and the member is refused like any other member the type doesn't have. An invalid one is refused.<br/>
/// The assembly declares its version with <see cref="SerializedDataVersionAttribute"/>.</remarks>
///<remarks>A type also skips the members that its base types declare removed.</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true)]
public sealed class RemovedMemberAttribute : Attribute
{
   //wip: replaces Compze.Internals.Serialization.RemovedMembersAttribute, which declares removed members with no version, so that
   //   nothing can tell when one of its declarations is no longer needed.
   //review-naming: RemovedMemberAttribute, with Name and Version.

   ///<summary>Declares that the type had a member serialized as <paramref name="name"/> before <paramref name="version"/> of its<br/>
   /// assembly's serialized data.</summary>
   public RemovedMemberAttribute(string name, int version)
   {
      Name = name;
      Version = version;
   }

   ///<summary>The name the removed member was serialized as.</summary>
   public string Name { get; }

   ///<summary>The version of its assembly's serialized data in which the member was removed.</summary>
   public int Version { get; }
}
