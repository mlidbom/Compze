using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

interface ITypermediaTransport
{
   Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   Task PostAsync(IAtMostOnceTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call);

   //The synchronous forms: each waits on the calling thread, needing no thread-pool thread.
   TResult Get<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class;
   void Post(IAtMostOnceTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call);
}
