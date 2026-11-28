using Compze.Abstractions.Time;
using Compze.Contracts;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

class InboxTessageStorage(ITessagingSqlLayer.IInboxSqlLayer sqlLayer, EndpointId endpointId) : Inbox.ITessageStorage
{
   readonly ITessagingSqlLayer.IInboxSqlLayer _sqlLayer = sqlLayer;
   readonly EndpointId _endpointId = endpointId;

   public async Task<ITessagingSqlLayer.SaveTessageResult> SaveIncomingTessageAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.SaveTessageAsync(tessage.TessageId, tessage.TessageTypeId, tessage.Body, tessage.DeliveryStreamPosition._assert().NotNull()).caf();

   public async Task SaveTessageSentToItselfAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.SaveTessageSentToItselfAsync(tessage.TessageId, tessage.TessageTypeId, tessage.Body, _endpointId).caf();

   public async Task<bool> TryClaimForHandlingAsync(TransportTessage.InComing tessage)
      => await _sqlLayer.TryClaimForHandlingAsync(tessage.TessageId).caf();

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync()
      => await _sqlLayer.GetUnHandledTessagesAsync().caf();

   public async Task MarkAsSucceededAsync(TransportTessage.InComing tessage)
      => (await _sqlLayer.MarkAsSucceededAsync(tessage.TessageId).caf())
               ._assert(affectedRows => affectedRows == 1);

   public async Task RecordFailedTryAsync(TransportTessage.InComing tessage, Exception exception, TimeSpan failingTime)
   {
      (await _sqlLayer.RecordFailedTryAsync(tessage.TessageId,
                                            exception.StackTrace ?? string.Empty,
                                            exception.Message,
                                            exception.GetType().GetFullNameCompilable(),
                                            failingTime).caf())
               ._assert(affectedRows => affectedRows == 1);
   }

   public async Task MarkAsFailedAsync(TransportTessage.InComing tessage) =>
      (await _sqlLayer.MarkAsFailedAsync(tessage.TessageId, UtcTimeSource.UtcNow).caf())
               ._assert(affectedRows => affectedRows == 1);

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(long afterGeneratedId, int pageSize)
      => await _sqlLayer.GetFailedTessagesAsync(afterGeneratedId, pageSize).caf();

   public async Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId)
      => await _sqlLayer.TryMarkForRetryAsync(tessageId).caf();

   public async Task StartAsync()
   {
      await _sqlLayer.InitAsync().caf();
      await _sqlLayer.OpenTheStreamToItselfAsync(_endpointId).caf();
   }
}
