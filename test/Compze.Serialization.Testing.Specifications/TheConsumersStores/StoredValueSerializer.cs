using Compze.Internals.Serialization;

namespace Compze.Serialization.Testing.Specifications.TheConsumersStores;

///<summary>Writes and reads what each of the consumer's stores holds, with Compze's serializer.</summary>
sealed class StoredValueSerializer(ICompzeSerializer serializer) : IStoredValueSerializer
{
   readonly ICompzeSerializer _serializer = serializer;

   public string Serialize(object value, Type storedType) => _serializer.Serialize(value, storedType);
   public object Deserialize(Type storedType, string json) => _serializer.Deserialize(storedType, json)!;
}
