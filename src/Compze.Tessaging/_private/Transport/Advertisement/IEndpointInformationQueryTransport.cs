using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging._private.Transport.Advertisement;

interface IEndpointInformationQueryTransport
{
   Task<TResult> GetAsync<TResult>(ITuery<TResult> query, EndpointAddress address, CancellationToken cancellationToken = default) where TResult : class;

   ///<summary>Gets as <see cref="GetAsync{TResult}"/> does, and waits on the calling thread for the result, through<br/>
   /// <see cref="IEndpointTransportClient.Send"/>: over named pipes and TCP it needs no thread-pool thread.</summary>
   TResult Get<TResult>(ITuery<TResult> query, EndpointAddress address, CancellationToken cancellationToken = default) where TResult : class;
}
