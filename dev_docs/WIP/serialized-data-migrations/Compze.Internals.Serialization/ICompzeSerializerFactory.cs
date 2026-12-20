using System.Text.Json.Serialization.Metadata;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization;

///<summary>Creates Compze's serializers, each for the serialized data versions that it reads and writes at.</summary>
///<remarks>At a version of an assembly, a change that is declared in a later version, with <see cref="RenamedFromAttribute"/> or<br/>
/// <see cref="RemovedMemberAttribute"/>, is not applied: the serializer reads and writes the type as it was before the change. A change<br/>
/// declared in that version or an earlier one is ignored. At the versions a build declares, every declaration is ignored, and the<br/>
/// serializer is the same as one for types with no declarations.</remarks>
public interface ICompzeSerializerFactory
{
   //wip: these two members become the static factories of ICompzeSerializer, replacing For and SkippingUnknownMembers, which take no
   //   versions. No serializer is then created without saying which versions it serializes at.

   ///<summary>A serializer of <paramref name="typeMap"/>'s types that reads and writes at <paramref name="versions"/>, with<br/>
   /// <paramref name="rules"/> as <see cref="ICompzeSerializer.For"/> takes them today.</summary>
   ICompzeSerializer At(SerializedDataVersions versions, ITypeMap typeMap, params Action<JsonTypeInfo>[] rules);

   ///<summary>A serializer of <paramref name="typeMap"/>'s types that reads and writes at <paramref name="versions"/>, and skips a<br/>
   /// serialized member that the type doesn't have, as <see cref="ICompzeSerializer.SkippingUnknownMembers"/> does today.</summary>
   ICompzeSerializer SkippingUnknownMembersAt(SerializedDataVersions versions, ITypeMap typeMap);
}
