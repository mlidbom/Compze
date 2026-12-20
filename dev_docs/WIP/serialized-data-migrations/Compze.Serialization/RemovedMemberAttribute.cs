namespace Compze.Serialization;

///<summary>Declares that a type lost a member in a version of its assembly's serialized data: before <see cref="InVersion"/> the type's<br/>
/// values were serialized with a member <see cref="SerializedAs"/>, which the type no longer has.<br/>
/// <c>[RemovedMember("Discount", inVersion: 14)] public class OrderSnapshot { … }</c></summary>
///<remarks>Compze's serializers read strictly: a serialized member that the type has no member for fails the read, saying which member,<br/>
/// so that no value is lost without a word. In data of a version before <see cref="InVersion"/> the serializer skips the removed member<br/>
/// instead. Data of that version or a later one never holds it: there the declaration is ignored, and the member is refused like any<br/>
/// other the type lacks. The assembly declares its version with <see cref="SerializedDataVersionAttribute"/>.</remarks>
///<remarks>A type also skips the members that its base types declare removed.</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true)]
public sealed class RemovedMemberAttribute : Attribute
{
   //wip: replaces Compze.Internals.Serialization.RemovedMembersAttribute, which names removed members with no version, so that
   //   nothing ever tells when one of its declarations can be deleted.
   //review-naming: RemovedMemberAttribute, with SerializedAs and InVersion, as RenamedFromAttribute has them.

   ///<summary>Declares that the type had a member serialized as <paramref name="serializedAs"/> before <paramref name="inVersion"/> of its<br/>
   /// assembly's serialized data.</summary>
   public RemovedMemberAttribute(string serializedAs, int inVersion)
   {
      SerializedAs = serializedAs;
      InVersion = inVersion;
   }

   ///<summary>What the removed member was serialized as.</summary>
   public string SerializedAs { get; }

   ///<summary>The version of its assembly's serialized data in which the member was removed.</summary>
   public int InVersion { get; }
}
