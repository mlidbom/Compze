using Compze.Internals.Serialization;
using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing.Specifications.TheConsumersStores;

///<summary>A store of the consumer's own: it stores each <see cref="IChore"/> in a <see cref="QueuedChore{TChore}"/>, known by the type id of that<br/>
/// type.</summary>
sealed class ChoreQueue : ISampledStore
{
   readonly bool _requiresChoresMapped;

   internal static readonly ChoreQueue Instance = new(requiresChoresMapped: false);

   ///<summary>A chore queue that has the chores' assembly mapped itself, whatever types the consumer declares: the chores are the store's own.</summary>
   internal static readonly ChoreQueue WithChoresOfItsOwn = new(requiresChoresMapped: true);

   ChoreQueue(bool requiresChoresMapped) => _requiresChoresMapped = requiresChoresMapped;

   public string SampleKind => "Chore";

   public TypeMapBuilder DeclareRequiredTypes(TypeMapBuilder types) => _requiresChoresMapped ? types.MapTypesFromAssemblyContaining<IChore>() : types;
   public bool IsStoredClass(Type type) => type.IsAssignableTo(typeof(IChore));
   public Type? FindStoredType(Type identifyingType) => identifyingType.IsConstructedGenericType && identifyingType.GetGenericTypeDefinition() == typeof(QueuedChore<>) ? identifyingType : null;
   public bool IsNoneType(Type type) => false;

   public IStoredValueSerializer CreateSerializer(ITypeMap typeMap) => new StoredValueSerializer(ICompzeSerializer.For(typeMap));
   public IStoredValueSerializer CreateSerializerAt(SerializedDataVersions versions, ITypeMap typeMap) => new StoredValueSerializer(ICompzeSerializer.At(versions, typeMap));
}
