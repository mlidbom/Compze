using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing;

///<summary>What <see cref="ISerializationSamples"/> needs to know of a store: which classes it persists, and how it writes and reads them.<br/>
/// A store's testing package implements it, and an application may, for a store of its own.</summary>
public interface ISampledStore
{
   ///<summary>What a value of the store is called in its sample files, such as <c>Tessage</c>, whose samples are in the folder <c>Tessages</c>.<br/>
   /// No two stores of a specification share one. Changing it makes the samples already stored unreadable.</summary>
   string SampleKind { get; }

   ///<summary>Declares the assemblies whose types the store's serializer requires mapped, whatever the application's own.</summary>
   TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types);

   ///<summary>Whether the store persists instances of the class <paramref name="type"/>, so that a value of it must be listed.</summary>
   bool IsStoredClass(Type type);

   ///<summary>The type that a value known by the type id of <paramref name="identifyingType"/> is read as, or null if the store persists no such<br/>
   /// value: mostly the type itself, but for a taggregate class the type of its snapshots.</summary>
   Type? FindStoredType(Type identifyingType);

   ///<summary>Whether a value of <paramref name="type"/> is an absence of a value, as an <c>Option&lt;T&gt;.None</c> is: a member that holds one<br/>
   /// holds no value.</summary>
   bool IsNoneType(Type type);

   ///<summary>The store's own serializer, at the serialized data versions the build declares.</summary>
   IStoredValueSerializer CreateSerializer(ITypeMap typeMap);

   ///<summary>The store's own serializer at <paramref name="versions"/>, as a migration reads what was stored at them.</summary>
   IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap);

   ///<summary>How to declare a member renamed or removed on purpose, where the store needs more than the declarations of<br/>
   /// Compze.SerializedData, which every failure recommends: a sentence or more for the failure's message. Null where they suffice.</summary>
   string? MemberChangeGuidance => null;
}
