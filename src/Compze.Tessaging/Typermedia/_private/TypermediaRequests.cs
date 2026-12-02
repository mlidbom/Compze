using Compze.TypeIdentifiers;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia._private;

///<summary>How a typermedia tessage is put into a <see cref="TransportRequest"/>, and its result read back out of the response:<br/>
/// the caller's half of every typermedia exchange, whether the request crosses the wire (<see cref="TypermediaTransport"/>) or<br/>
/// the endpoint serves it itself (<see cref="TypermediaLoopback"/>).</summary>
class TypermediaRequests
{
   readonly ITypermediaSerializer _serializer;
   readonly ITypeMap _typeMap;

   internal TypermediaRequests(ITypermediaSerializer serializer, ITypeMap typeMap)
   {
      _serializer = serializer;
      _typeMap = typeMap;
   }

   internal TransportRequest RequestFor(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallDeadline deadline) =>
      new(kind,
          (tessage as IAtMostOnceTessage)?.Id ?? TessageId.New(),
          _typeMap.GetId(tessage.GetType()),
          _serializer.SerializeTessage(tessage), deadline: deadline);

   internal TResult ResultFrom<TResult>(string response) where TResult : class => _serializer.DeserializeResult<TResult>(response);
}
