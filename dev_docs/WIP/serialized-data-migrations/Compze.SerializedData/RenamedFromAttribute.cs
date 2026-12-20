namespace Compze.SerializedData;

///<summary>Declares that a member was renamed in a version of its assembly's serialized data: before <see cref="Version"/>, its values<br/>
/// were serialized as <see cref="PreviousName"/>.<br/>
/// <c>[RenamedFrom("WhyRefused", version: 14)] public string? RefusalReason { get; }</c></summary>
///<remarks>A migration reads data that was stored at a version before <see cref="Version"/> with the member as<br/>
/// <see cref="PreviousName"/>, and rewrites it with the member's current name: see <see cref="ISerializedDataMigrator"/>. When a<br/>
/// container serializes, a valid declaration is ignored, and an invalid one is refused. The assembly declares its version with<br/>
/// <see cref="SerializedDataVersionAttribute"/>.</remarks>
///<remarks>A member that was renamed more than once has a declaration for each rename, such as from <c>Kept</c> in version 9 and from<br/>
/// <c>Approved</c> in version 14: it is <c>Kept</c> before version 9, and <c>Approved</c> in the versions 9 to 13.</remarks>
///<remarks>On a property of an interface, it applies to that property in every class that implements the interface: a renamed property<br/>
/// of a tevent interface is declared once, on the interface.</remarks>
///<remarks>It is for a renamed member of your own types. A member that maps another program's format uses System.Text.Json's<br/>
/// <c>[JsonPropertyName]</c>, which applies at every version.</remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class RenamedFromAttribute : Attribute
{
   //review-naming: RenamedFromAttribute, with PreviousName and Version.

   ///<summary>Declares that the member was serialized as <paramref name="previousName"/> before <paramref name="version"/> of its<br/>
   /// assembly's serialized data.</summary>
   public RenamedFromAttribute(string previousName, int version)
   {
      PreviousName = previousName;
      Version = version;
   }

   ///<summary>The name the member was serialized as before the rename.</summary>
   public string PreviousName { get; }

   ///<summary>The version of its assembly's serialized data in which the member was renamed.</summary>
   public int Version { get; }
}
