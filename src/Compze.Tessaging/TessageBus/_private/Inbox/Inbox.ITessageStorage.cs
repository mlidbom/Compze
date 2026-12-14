using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   internal interface ITessageStorage
   {
      Task<ITessagingSqlLayer.SaveTessageResult> SaveIncomingTessageAsync(TransportTessage.InComing tessage);

      ///<summary>The sequence number of the last tessage admitted from <paramref name="senderEndpointId"/>'s delivery stream — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.GetLastAdmittedSequenceNumberAsync"/>.</summary>
      Task<long> GetLastAdmittedSequenceNumberAsync(EndpointId senderEndpointId);

      ///<summary>Admits a tessage the endpoint sends itself, in the sender's ambient transaction, on the calling thread — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.SaveTessageSentToItself"/>.</summary>
      void SaveTessageSentToItself(TransportTessage.InComing tessage);

      ///<summary>The asynchronous form of <see cref="SaveTessageSentToItself"/> — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.SaveTessageSentToItselfAsync"/>.</summary>
      Task SaveTessageSentToItselfAsync(TransportTessage.InComing tessage);

      ///<summary>Claims the tessage for the caller's handling execution, exclusively, riding its ambient handling<br/>
      /// transaction — see <see cref="ITessagingSqlLayer.IInboxSqlLayer.TryClaimForHandlingAsync"/>. False means the tessage<br/>
      /// is not this execution's to handle, and the caller skips without touching it.</summary>
      Task<bool> TryClaimForHandlingAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken);

      ///<summary>The inbox's recovery backlog: every admitted tessage whose handling has not finished, in admission order —<br/>
      /// see <see cref="ITessagingSqlLayer.IInboxSqlLayer.GetUnHandledTessagesAsync"/>.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync(CancellationToken cancellationToken);

      Task MarkAsSucceededAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken);

      ///<summary>Records a failed try of the tessage's handling, with how long its handling has now been failing — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.RecordFailedTryAsync"/>. False if handling already committed.</summary>
      Task<bool> TryRecordFailedTryAsync(TransportTessage.InComing tessage, HandlingFailure failure, TimeSpan failingTime, CancellationToken cancellationToken);

      ///<summary>Marks the tessage failed, recording when, and answers that time as recorded — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.MarkAsFailedAsync"/>.</summary>
      Task<DateTime> MarkAsFailedAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken);

      ///<summary>The failed rows selected by <paramref name="query"/>, oldest mark first and ties in admission order.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken);

      ///<summary>Makes a tessage marked failed unhandled again, for a retry, answering it only to the call that changed it — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.TryMarkForRetryAsync"/>.</summary>
      Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>Creates the inbox's tables if they don't exist yet, and opens the endpoint's stream to itself — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.OpenTheStreamToItselfAsync"/>.</summary>
      Task StartAsync();
   }
}
