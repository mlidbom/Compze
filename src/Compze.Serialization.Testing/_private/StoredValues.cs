using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing._private;

///<summary>Values of a type map's types as one <see cref="ISampledStore"/> stores them: written as the store writes them, and read back as it<br/>
/// reads them. For checking that what an earlier build stored still reads, with nothing lost.</summary>
///<remarks>A value is read as it was serialized at the serialized data versions it was stored at, as a migration reads it, and written<br/>
/// again by the store's own serializer, at the versions the build declares.</remarks>
sealed class StoredValues
{
   readonly ISampledStore _store;
   readonly ITypeMap _typeMap;
   readonly IStoredValueSerializer _currentSerializer;
   readonly Dictionary<SerializedDataVersions, VersionedReader> _readersByVersion = [];

   ///<summary>The values of the types <paramref name="typeMap"/> maps, which must map what <paramref name="store"/>'s serializer requires mapped.</summary>
   internal StoredValues(ISampledStore store, ITypeMap typeMap)
   {
      _store = store;
      _typeMap = typeMap;
      _currentSerializer = store.CreateSerializer(typeMap);
   }

   ///<summary>What the store stores of <paramref name="value"/>, stored as a <paramref name="storedType"/>.</summary>
   internal string Serialize(object value, Type storedType) => _currentSerializer.Serialize(value, storedType);

   ///<summary>Reads <paramref name="json"/>, stored as a <paramref name="storedType"/> at <paramref name="storedVersions"/>, as a migration reads<br/>
   /// it, writes what it read again as the store writes it, and lists what that lost of what <paramref name="json"/> holds: a line for each<br/>
   /// member lost, with what was stored and what came back. Throws as the store's reader does where it can't read <paramref name="json"/>.</summary>
   internal IReadOnlyList<string> GetRoundTripLosses(Type storedType, string json, SerializedDataVersions storedVersions)
   {
      var reader = GetReader(storedVersions);
      return reader.StoredJson.DescribeLosses(storedType, stored: json, rewritten: Serialize(reader.Serializer.Deserialize(storedType, json), storedType));
   }

   ///<summary>Each member <paramref name="json"/>, stored as a <paramref name="storedType"/> at <paramref name="storedVersions"/>, holds, of the type it is a<br/>
   /// member of, wherever that type sits in it, and whether it holds a value there: a member renamed since by its current name.</summary>
   internal IReadOnlyList<StoredMember> GetStoredMembers(Type storedType, string json, SerializedDataVersions storedVersions) => GetReader(storedVersions).StoredJson.GetStoredMembers(storedType, json);

   VersionedReader GetReader(SerializedDataVersions versions)
   {
      if(!_readersByVersion.TryGetValue(versions, out var reader))
         _readersByVersion.Add(versions, reader = new VersionedReader(_store.CreateSerializerAt(versions, _typeMap), IStoredJson.At(versions, _typeMap, _store.IsNoneType)));
      return reader;
   }

   ///<summary>What reads values stored at one set of serialized data versions: the store's serializer at those versions, and the stored<br/>
   /// JSON at them, which a rewrite at the build's versions is compared with.</summary>
   sealed class VersionedReader(IStoredValueSerializer serializer, IStoredJson storedJson)
   {
      internal IStoredValueSerializer Serializer { get; } = serializer;
      internal IStoredJson StoredJson { get; } = storedJson;
   }
}
