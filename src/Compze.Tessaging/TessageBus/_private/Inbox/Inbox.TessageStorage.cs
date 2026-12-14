using Compze.Tessaging._private.EndpointCatalog;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Contracts;
using Compze.Tessaging.Administration;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

class InboxTessageStorage(ITessagingSqlLayer.IInboxSqlLayer sqlLayer, EndpointId endpointId, InboxClock clock, EndpointProcessLock processLock) : Inbox.ITessageStorage
{
   readonly ITessagingSqlLayer.IInboxSqlLayer _sqlLayer = sqlLayer;
   readonly EndpointProcessLock _processLock = processLock;
   readonly InboxClock _clock = clock;
   readonly EndpointId _endpointId = endpointId;
   volatile bool _catalogInitializedWhileOwningTheInbox;

   public async Task<ITessagingSqlLayer.SaveTessageResult> SaveIncomingTessageAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.SaveTessageAsync(tessage.TessageId, tessage.TessageTypeId, tessage.Body, tessage.DeliveryStreamPosition._assert().NotNull()).caf();

   public async Task<long> GetLastAdmittedSequenceNumberAsync(EndpointId senderEndpointId)
      => await _sqlLayer.GetLastAdmittedSequenceNumberAsync(senderEndpointId, CancellationToken.None).caf();

   public void SaveTessageSentToItself(TransportTessage.InComing tessage)
      => _sqlLayer.SaveTessageSentToItself(tessage.TessageId, tessage.TessageTypeId, tessage.Body, _endpointId);

   public async Task SaveTessageSentToItselfAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.SaveTessageSentToItselfAsync(tessage.TessageId, tessage.TessageTypeId, tessage.Body, _endpointId, CancellationToken.None).caf();

   public async Task<bool> TryClaimForHandlingAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken)
      => await _sqlLayer.TryClaimForHandlingAsync(tessage.TessageId, cancellationToken).caf();

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync(CancellationToken cancellationToken)
      => await _sqlLayer.GetUnHandledTessagesAsync(cancellationToken).caf();

   public async Task MarkAsSucceededAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken)
      => (await _sqlLayer.MarkAsSucceededAsync(tessage.TessageId, cancellationToken).caf())
               ._assert(affectedRows => affectedRows == 1);

   //A commit is attempted only after the database acknowledges the update that holds the row lock. After an
   //uncertain acknowledgement, the next start's recovery scan therefore waits for this particular write.
   public async Task<bool> TryRecordFailedTryAsync(TransportTessage.InComing tessage, HandlingFailure failure, TimeSpan failingTime, CancellationToken cancellationToken) =>
      (await InCancellableTransactionAsync(() => _sqlLayer.RecordFailedTryAsync(tessage.TessageId, failure.StackTrace, failure.Message, failure.ExceptionType, failingTime, cancellationToken), cancellationToken).caf()) == 1;

   public async Task<DateTime> MarkAsFailedAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken)
   {
      //Whole microseconds are the finest resolution every SQL layer can persist and read back.
      var markedFailedUtc = _clock.UtcNowToStore;
      (await InCancellableTransactionAsync(() => _sqlLayer.MarkAsFailedAsync(tessage.TessageId, tessage.TessageTypeId, tessage.WrappedTeventTypeId, markedFailedUtc, cancellationToken), cancellationToken).caf())
         ._assert(affectedRows => affectedRows == 1);
      return markedFailedUtc;
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken)
   {
      if(query.TessageType != null && (!_catalogInitializedWhileOwningTheInbox || !_processLock.IsHeld)) await _sqlLayer.InitAsync(includeUnhandledTypes: false).caf();
      return await _sqlLayer.GetFailedTessagesAsync(query, cancellationToken).caf();
   }

   public async Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken)
      => await InCancellableTransactionAsync(() => _sqlLayer.TryMarkForRetryAsync(tessageId, cancellationToken), cancellationToken).caf();

   //Check cancellation before voting to commit. Once the write commits, its caller must finish the matching change to the line.
   static Task<TResult> InCancellableTransactionAsync<TResult>(Func<Task<TResult>> write, CancellationToken cancellationToken) =>
      TransactionScopeCe.ExecuteAsync(async () =>
      {
         var result = await write().caf();
         cancellationToken.ThrowIfCancellationRequested();
         return result;
      });

   public async Task StartAsync()
   {
      await _sqlLayer.InitAsync().caf();
      await _sqlLayer.OpenTheStreamToItselfAsync(_endpointId).caf();
      _catalogInitializedWhileOwningTheInbox = true;
   }
}
