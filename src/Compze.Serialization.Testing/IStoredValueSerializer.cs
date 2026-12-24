namespace Compze.Serialization.Testing;

///<summary>Writes and reads values as an <see cref="ISampledStore"/> does.</summary>
public interface IStoredValueSerializer
{
   ///<summary>The JSON the store writes of <paramref name="value"/>, stored as a <paramref name="storedType"/>.</summary>
   string Serialize(object value, Type storedType);

   ///<summary>The <paramref name="storedType"/> the store reads from <paramref name="json"/>. Throws, as the store does, where it can't read it.</summary>
   object Deserialize(Type storedType, string json);
}
