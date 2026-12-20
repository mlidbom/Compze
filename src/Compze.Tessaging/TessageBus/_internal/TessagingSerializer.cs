using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.TessageBus._internal;

///<summary>The Tessaging pipeline's own serializer: the format of every <see cref="ITessage"/> the pipeline sends and<br/>
/// receives. That format is both the wire body and what the inbox/outbox store, because the outbox persists the wire-ready body<br/>
/// to guarantee exactly-once delivery.</summary>
///<remarks>Each conversation protocol serializes independently: Typermedia through <see cref="Compze.Tessaging.Typermedia._private.TypermediaSerializer"/>, and endpoint<br/>
/// discovery through its fixed framework-internal format. What must agree is the sender's and receiver's serializer per protocol,<br/>
/// across processes — not the protocols' serializers with each other.</remarks>
sealed class TessagingSerializer
{
   readonly ICompzeSerializer _serializer;
   readonly ICompzeSerializer _receivedTeventReader;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => RequireSerializationTypeMappings(registrar)
        .Register(Singleton.For<TessagingSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new TessagingSerializer(typeMap)));

   ///<summary>Requires of the container's type map the mappings of the assemblies whose types every tessage's serialization may hold.</summary>
   internal static IComponentRegistrar RequireSerializationTypeMappings(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<TessagingSerializer>();

   internal TessagingSerializer(ITypeMap typeMap) : this(ICompzeSerializer.For(typeMap), ICompzeSerializer.SkippingUnknownMembers(typeMap)) {}

   TessagingSerializer(ICompzeSerializer serializer, ICompzeSerializer receivedTeventReader)
   {
      _serializer = serializer;
      _receivedTeventReader = receivedTeventReader;
   }

   ///<summary>The serializer of tessages stored at <paramref name="versions"/>, in an inbox or an outbox: it reads and writes each tessage<br/>
   /// as it was serialized at those versions, as a migration reads what was stored before a change declared in a later version. It reads a<br/>
   /// publication from another endpoint skipping members it doesn't know, as this pipeline's own serializer does. See<br/>
   /// <see cref="ICompzeSerializer.At"/> and <see cref="ICompzeSerializer.SkippingUnknownMembersAt"/>.</summary>
   internal static TessagingSerializer At(SerializedDataVersions versions, ITypeMap typeMap) =>
      new(ICompzeSerializer.At(versions, typeMap), ICompzeSerializer.SkippingUnknownMembersAt(versions, typeMap));

   internal string SerializeTessage(ITessage tessage) => _serializer.Serialize(tessage);

   ///<summary>Reads a tommand or the endpoint's own saved tessage, including a tevent it has yet to publish.</summary>
   internal ITessage DeserializeTessage(Type tessageType, string json) => (ITessage)_serializer.Deserialize(tessageType, json)!;

   ///<summary>Reads a publication from another endpoint, including on inbox recovery or retry.<br/>
   /// The subscriber can skip members a newer publisher added.</summary>
   internal ITevent DeserializeReceivedTevent(Type teventType, string json) => (ITevent)_receivedTeventReader.Deserialize(teventType, json)!;
}
