namespace Compze.Serialization;

///<summary>Declares that a member was renamed in a version of its assembly's serialized data: before <see cref="InVersion"/> its values<br/>
/// were serialized as <see cref="SerializedAs"/>.<br/>
/// <c>[RenamedFrom("WhyRefused", inVersion: 14)] public string? RefusalReason { get; }</c></summary>
///<remarks>Compze's serializer reads data of a version before <see cref="InVersion"/> with the member as <see cref="SerializedAs"/>, and<br/>
/// data of that version or a later one with the member as it is serialized now, ignoring the declaration. The assembly declares its<br/>
/// version with <see cref="SerializedDataVersionAttribute"/>.</remarks>
///<remarks>A member renamed more than once has a declaration for each rename, such as from <c>Kept</c> in version 9 and from<br/>
/// <c>Approved</c> in version 14: data before version 9 has it as <c>Kept</c>, and data of the versions 9 to 13 as <c>Approved</c>.</remarks>
///<remarks>On a property of an interface, it holds for that property of every class that implements the interface: a renamed property of<br/>
/// a tevent interface is declared once, on the interface.</remarks>
///<remarks>It is for a member of your own that was renamed. A member that maps another program's format keeps System.Text.Json's<br/>
/// <c>[JsonPropertyName]</c>, which holds whatever the version.</remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true)]
public sealed class RenamedFromAttribute : Attribute
{
   //review-naming: RenamedFromAttribute, with SerializedAs and InVersion: read as "renamed from WhyRefused in version 14".

   ///<summary>Declares that the member was serialized as <paramref name="serializedAs"/> before <paramref name="inVersion"/> of its<br/>
   /// assembly's serialized data.</summary>
   public RenamedFromAttribute(string serializedAs, int inVersion)
   {
      SerializedAs = serializedAs;
      InVersion = inVersion;
   }

   ///<summary>What the member was serialized as before the rename.</summary>
   public string SerializedAs { get; }

   ///<summary>The version of its assembly's serialized data in which the member was renamed.</summary>
   public int InVersion { get; }
}
