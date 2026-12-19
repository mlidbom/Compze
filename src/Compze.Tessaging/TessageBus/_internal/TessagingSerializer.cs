using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.SystemTextJson._internal;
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
   readonly CompzesSystemTextJsonSerializer _serializer;
   readonly CompzesSystemTextJsonSerializer _receivedTeventReader;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<TessagingSerializer>()
        .Register(Singleton.For<TessagingSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new TessagingSerializer(typeMap)));

   internal TessagingSerializer(ITypeMap typeMap)
   {
      _serializer = new CompzesSystemTextJsonSerializer(typeMap);
      _receivedTeventReader = CompzesSystemTextJsonSerializer.SkippingUnknownMembers(typeMap);
   }

   internal string SerializeTessage(ITessage tessage) => _serializer.Serialize(tessage);

   ///<summary>Reads a tommand or the endpoint's own saved tessage, including a tevent it has yet to publish.</summary>
   internal ITessage DeserializeTessage(Type tessageType, string json) => (ITessage)_serializer.Deserialize(tessageType, json);

   ///<summary>Reads a publication from another endpoint, including on inbox recovery or retry.<br/>
   /// The subscriber can skip members a newer publisher added.</summary>
   internal ITevent DeserializeReceivedTevent(Type teventType, string json) => (ITevent)_receivedTeventReader.Deserialize(teventType, json);
}
