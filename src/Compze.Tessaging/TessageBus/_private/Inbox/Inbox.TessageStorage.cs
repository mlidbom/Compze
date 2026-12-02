using Compze.Tessaging._private.EndpointCatalog;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.Administration._private;
using Compze.Contracts;
using Compze.Internals.SystemCE;
using Compze.Tessaging.Administration;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

class InboxTessageStorage(ITessagingSqlLayer.IInboxSqlLayer sqlLayer, EndpointId endpointId, AdministrationSettings administration, EndpointProcessLock processLock) : Inbox.ITessageStorage
{
   readonly ITessagingSqlLayer.IInboxSqlLayer _sqlLayer = sqlLayer;
   readonly EndpointProcessLock _processLock = processLock;
   readonly AdministrationSettings _administration = administration;
   readonly EndpointId _endpointId = endpointId;
   volatile bool _catalogInitializedWhileOwningTheInbox;

   public async Task<ITessagingSqlLayer.SaveTessageResult> SaveIncomingTessageAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.SaveTessageAsync(tessage.TessageId, tessage.TessageTypeId, tessage.Body, tessage.DeliveryStreamPosition._assert().NotNull()).caf();

   public async Task SaveTessageSentToItselfAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken)
      => await _sqlLayer.SaveTessageSentToItselfAsync(tessage.TessageId, tessage.TessageTypeId, tessage.Body, _endpointId, cancellationToken).caf();

   public async Task<bool> TryClaimForHandlingAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.TryClaimForHandlingAsync(tessage.TessageId).caf();

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync()
      => await _sqlLayer.GetUnHandledTessagesAsync().caf();

   public async Task MarkAsSucceededAsync(TransportTessage.InComing tessage)
      => (await _sqlLayer.MarkAsSucceededAsync(tessage.TessageId).caf())
               ._assert(affectedRows => affectedRows == 1);

   //A commit is attempted only after the database acknowledges the update that holds the row lock. After an
   //uncertain acknowledgement, a locking read on a new transaction can therefore settle this particular write.
   public async Task<bool> TryRecordFailedTryAsync(TransportTessage.InComing tessage, HandlingFailure failure, TimeSpan failingTime) =>
      (await TransactionScopeCe.ExecuteAsync(() => _sqlLayer.RecordFailedTryAsync(tessage.TessageId, failure.StackTrace, failure.Message, failure.ExceptionType, failingTime)).caf()) == 1;

   public async Task<DateTime> MarkAsFailedAsync(TransportTessage.InComing tessage)
   {
      //Whole microseconds are the finest resolution every SQL layer can persist and read back.
      var markedFailedUtc = _administration.UtcNow;
      (await TransactionScopeCe.ExecuteAsync(() => _sqlLayer.MarkAsFailedAsync(tessage.TessageId, tessage.TessageTypeId, tessage.WrappedTeventTypeId, markedFailedUtc)).caf())
         ._assert(affectedRows => affectedRows == 1);
      return markedFailedUtc;
   }

   public Task<(int FailedTries, DateTime? MarkedFailedUtc)> ReadFailureStateAsync(TessageId tessageId) =>
      TransactionScopeCe.ExecuteAsync(() => _sqlLayer.ReadFailureStateAsync(tessageId));

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query)
   {
      if(query.TessageType != null && (!_catalogInitializedWhileOwningTheInbox || !_processLock.IsHeld)) await _sqlLayer.InitAsync(includeUnhandledTypes: false).caf();
      return await _sqlLayer.GetFailedTessagesAsync(query).caf();
   }

   public async Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId)
      => await _sqlLayer.TryMarkForRetryAsync(tessageId).caf();

   public async Task StartAsync()
   {
      await _sqlLayer.InitAsync().caf();
      await _sqlLayer.OpenTheStreamToItselfAsync(_endpointId).caf();
      _catalogInitializedWhileOwningTheInbox = true;
   }
}
