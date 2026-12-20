using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>What the administration API requires of an endpoint's inbox.</summary>
interface IInboxAdministration
{
   ///<summary>The failed rows selected by <paramref name="query"/>, oldest mark first and ties in admission order.</summary>
   Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken);

   ///<summary>Retries the tessage if it is still marked failed: the inbox makes it unhandled again, its failing duration zero, and<br/>
   /// enqueues it. Does nothing when the tessage isn't marked failed, as once it has been retried. Rejected before the inbox's<br/>
   /// recovery scan, and once the endpoint's stop has ended. <paramref name="cancellationToken"/> ends the wait for the inbox's<br/>
   /// turn, and the retry's write while it is uncommitted.</summary>
   Task RetryAsync(TessageId tessageId, CancellationToken cancellationToken);
}
