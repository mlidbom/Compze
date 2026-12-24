using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Sends typermedia tessages to the endpoint at an address. A failed exchange surfaces as a <see cref="PeerExchangeFailedException"/>,<br/>
/// which says whether the call can be sent again. <see cref="RemotableTypermediaNavigator"/> exposes its caller exception.</summary>
interface ITypermediaTransport
{
   Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   Task<TResult> PostAsync<TResult>(IRemotableTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   Task PostAsync(IRemotableTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call);

   //The synchronous forms: each waits on the calling thread, needing no thread-pool thread.
   TResult Get<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   TResult Post<TResult>(IRemotableTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   void Post(IRemotableTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call);
}
