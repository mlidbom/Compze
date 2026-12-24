using Compze.Abstractions;
using Compze.Internals.Serialization;
using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing.Specifications.TheConsumersStores;

///<summary>A store of the consumer's own: it persists each <see cref="Cat"/> as a <see cref="CatSnapshot"/>, known by a name the consumer gives<br/>
/// the class, or by its type id.</summary>
sealed class CatStore : ISampledStore
{
   internal static readonly CatStore Instance = new();
   CatStore() {}

   ///<summary>What <see cref="MemberChangeGuidance"/> says.</summary>
   internal const string Guidance = "No migration rewrites the cat store: a member of a cat's snapshot retains its stored name with [JsonPropertyName(\"…\")].";

   public string SampleKind => "Snapshot";

   public TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types) => types.MapTypesFromAssemblyContaining<EntityId>();
   public bool IsStoredClass(Type type) => type == typeof(Cat);
   public Type? FindStoredType(Type identifyingType) => identifyingType == typeof(Cat) ? typeof(CatSnapshot) : null;
   public bool IsNoneType(Type type) => type.IsConstructedGenericType && type.GetGenericTypeDefinition() == typeof(Option<>.None);

   public IStoredValueSerializer CreateSerializer(ITypeMap typeMap) => new StoredValueSerializer(ICompzeSerializer.For(typeMap));
   public IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap) => new StoredValueSerializer(ICompzeSerializer.At(versions, typeMap));

   public string MemberChangeGuidance => Guidance;
}
