using Compze.Abstractions;
using Compze.DocumentDb._internal;
using Compze.Serialization.Testing;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.DocumentDb.Testing._private;

///<summary>The document db, to the serialization samples: it stores documents, each known by its type id. Any class may be a document's.</summary>
sealed class SampledDocumentDb : ISampledStore
{
   internal static readonly SampledDocumentDb Instance = new();
   SampledDocumentDb() {}

   public string SampleKind => "Document";

   public TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types) => types;
   public bool IsStoredClass(Type type) => false;
   public Type FindStoredType(Type identifyingType) => identifyingType;
   public bool IsNoneType(Type type) => Option.IsNoneType(type);

   public IStoredValueSerializer CreateSerializer(ITypeMap typeMap) => new Serializer(new DocumentDbSerializer(typeMap));
   public IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap) => new Serializer(DocumentDbSerializer.At(versions, typeMap));

   sealed class Serializer(DocumentDbSerializer serializer) : IStoredValueSerializer
   {
      readonly DocumentDbSerializer _serializer = serializer;
      public string Serialize(object value, Type storedType) => _serializer.Serialize(value);
      public object Deserialize(Type storedType, string json) => _serializer.Deserialize(storedType, json)!;
   }
}
