using System.Text.Json.Serialization.Metadata;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization;

///<summary>Creates a serializer that reads data as it was serialized at earlier serialized data versions: for a migration, which reads<br/>
/// what a store contains with it, and for serialization samples, which were stored at the versions of their time.</summary>
///<remarks>At a version of an assembly, a change that is declared in a later version, with <see cref="RenamedFromAttribute"/> or<br/>
/// <see cref="RemovedMemberAttribute"/>, is not applied: the serializer reads the type as it was serialized before the change. A change<br/>
/// declared in that version or an earlier one is ignored.</remarks>
public interface ICompzeSerializerFactory
{
   //wip: these two members become static factories of ICompzeSerializer, beside For and SkippingUnknownMembers. Those stay as they
   //   are: the serializers they create ignore every declaration, which is serializing at the versions the build declares.

   ///<summary>A serializer of <paramref name="typeMap"/>'s types that reads and writes at <paramref name="versions"/>, with<br/>
   /// <paramref name="rules"/> as <see cref="ICompzeSerializer.For"/> takes them.</summary>
   ICompzeSerializer At(SerializedDataVersions versions, ITypeMap typeMap, params Action<JsonTypeInfo>[] rules);

   ///<summary>A serializer of <paramref name="typeMap"/>'s types that reads and writes at <paramref name="versions"/>, and skips a<br/>
   /// serialized member that the type doesn't have, as <see cref="ICompzeSerializer.SkippingUnknownMembers"/> does: for the migrator<br/>
   /// of an endpoint's inbox, which reads a tevent that another endpoint published as the inbox itself reads it.</summary>
   ICompzeSerializer SkippingUnknownMembersAt(SerializedDataVersions versions, ITypeMap typeMap);
}
