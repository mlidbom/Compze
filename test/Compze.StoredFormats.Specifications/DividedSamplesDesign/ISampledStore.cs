using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.StoredFormats.Specifications.DividedSamplesDesign;

///<summary>What the samples need to know of a store: which classes it persists, and how it writes and reads them. It is all that the core<br/>
/// knows of any store. A store's testing package implements it, and an application may, for a store of its own.</summary>
interface ISampledStore
{
   ///<summary>What a value of the store is called in its sample files, such as <c>Tessage</c>, whose samples are in the folder <c>Tessages</c>.<br/>
   /// Today's four stay as they are, so every sample already stored still reads.</summary>
   string SampleKind { get; }

   ///<summary>Declares the assemblies whose types the store's serializer requires mapped, whatever the application's own.</summary>
   TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types);

   ///<summary>Whether the store persists instances of <paramref name="class"/>, so that a value of it must be listed.</summary>
   bool IsStoredClass(Type @class);

   ///<summary>The type that a value identified by the type id of <paramref name="identifyingType"/> is read as: that type itself, or, for a<br/>
   /// taggregate class, the type of its snapshots.</summary>
   Type GetStoredType(Type identifyingType);

   ///<summary>Whether <paramref name="type"/> is an absence of a value, as <c>Option&lt;T&gt;.None</c> is.</summary>
   bool IsNoneType(Type type);

   ///<summary>The store's own serializer, at the serialized data versions the build declares.</summary>
   IStoredValueSerializer CreateSerializer(ITypeMap typeMap);

   ///<summary>The store's own serializer at <paramref name="versions"/>, as a migration reads what was stored at them.</summary>
   IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap);

   ///<summary>What a failure recommends for a renamed or removed member, beyond what holds for every store. Null for most: only a memory<br/>
   /// image state store has more to say, for its JSON files.</summary>
   string? MemberChangeGuidance { get; }
}

///<summary>Writes and reads values as a store does.</summary>
interface IStoredValueSerializer
{
   string Serialize(object value, Type storedType);
   object Deserialize(Type storedType, string json);
}

///<summary>A value listed as a sample, with how its store knows it.</summary>
sealed class SampleValue
{
   SampleValue(object value, Type storedType, Type storedClass, Type? identifyingType, string? storedName)
   {
      Value = value;
      StoredType = storedType;
      StoredClass = storedClass;
      IdentifyingType = identifyingType;
      StoredName = storedName;
   }

   ///<summary>A value its store knows by the type id of <paramref name="identifyingType"/>.</summary>
   ///<param name="value">The value, as the store is given it.</param>
   ///<param name="storedType">The type it is written as.</param>
   ///<param name="storedClass">The class it counts as a value of: a tevent's own, though it is written in its wrapper.</param>
   ///<param name="identifyingType">The type whose type id the store knows it by.</param>
   internal static SampleValue IdentifiedByType(object value, Type storedType, Type storedClass, Type identifyingType) => new(value, storedType, storedClass, identifyingType, storedName: null);

   ///<summary>A value its store knows by <paramref name="storedName"/>, a name that outlives renaming the class, such as a folder's.</summary>
   internal static SampleValue IdentifiedByName(object value, Type storedType, Type storedClass, string storedName) => new(value, storedType, storedClass, identifyingType: null, storedName);

   internal object Value { get; }
   internal Type StoredType { get; }
   internal Type StoredClass { get; }
   internal Type? IdentifyingType { get; }
   internal string? StoredName { get; }
}
