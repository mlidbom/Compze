using Compze.TypeIdentifiers;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

///<summary>How a typermedia tessage is put into a <see cref="TransportRequest"/>, and its result read back out of the response:<br/>
/// the caller's half of every typermedia exchange, whether the request crosses the wire (<see cref="TypermediaTransport"/>) or<br/>
/// the endpoint serves it itself (<see cref="TypermediaLoopback"/>).</summary>
class TypermediaRequests
{
   readonly TypermediaSerializer _serializer;
   readonly ITypeMap _typeMap;

   internal TypermediaRequests(TypermediaSerializer serializer, ITypeMap typeMap)
   {
      _serializer = serializer;
      _typeMap = typeMap;
   }

   internal TransportRequest CreateRequest(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallBudget budget) =>
      new(kind,
          (tessage as IAtMostOnceTessage)?.Id ?? TessageId.New(),
          _typeMap.GetId(tessage.GetType()),
          _serializer.SerializeTessage(tessage), budget: budget);

   ///<summary>The result of <paramref name="tessage"/> that <paramref name="response"/> holds, read as the result type <paramref name="tessage"/><br/>
   /// declares, as the serving endpoint wrote it. <typeparamref name="TResult"/> may be a base type of it, since<br/>
   /// <see cref="ITypermediaTessage{TResult}"/> is covariant.</summary>
   internal TResult DeserializeResult<TResult>(ITypermediaTessage<TResult> tessage, string response) where TResult : class =>
      (TResult)_serializer.DeserializeResult(tessage.ResultType, response);
}
