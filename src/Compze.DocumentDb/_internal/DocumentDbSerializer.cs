using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.DocumentDb._internal;

///<summary>The document db's serializer: what it writes of each document it stores, and reads back.</summary>
sealed class DocumentDbSerializer
{
   readonly ICompzeSerializer _serializer;

   internal static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<DocumentDbSerializer>()
                                     .CreatedBy((ITypeMap typeMap) => new DocumentDbSerializer(typeMap)));

   internal DocumentDbSerializer(ITypeMap typeMap) : this(ICompzeSerializer.For(typeMap)) {}

   DocumentDbSerializer(ICompzeSerializer serializer) => _serializer = serializer;

   ///<summary>The serializer of documents stored at <paramref name="versions"/>: it reads and writes each document as it was serialized<br/>
   /// at those versions, as a migration reads what was stored before a change declared in a later version. See<br/>
   /// <see cref="ICompzeSerializer.At"/>.</summary>
   internal static DocumentDbSerializer At(SerializedDataVersions versions, ITypeMap typeMap) => new(ICompzeSerializer.At(versions, typeMap));

   internal string Serialize(object document) => _serializer.Serialize(document);
   internal object? Deserialize(Type type, string json) => _serializer.Deserialize(type, json);
}
