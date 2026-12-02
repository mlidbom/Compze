using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>What the administration API asks of an endpoint's inbox.</summary>
interface IInboxAdministration
{
   ///<summary>At most <paramref name="pageSize"/> of the tessages the inbox marked failed, starting at<br/>
   /// <paramref name="cursor"/> — see <see cref="ITessagingSqlLayer.IInboxSqlLayer.GetFailedTessagesAsync"/>.</summary>
   Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesCursor cursor, int pageSize, Type? tessageType = null);

   ///<summary>Retries the tessage if it is still marked failed: the inbox makes it unhandled again, its failing time zero, and<br/>
   /// enqueues it. Does nothing when the tessage isn't marked failed, as once it has been retried. Refused before the inbox's<br/>
   /// recovery scan, and once the endpoint's stop has ended.</summary>
   Task RetryAsync(TessageId tessageId);
}
