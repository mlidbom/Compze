using Compze.Tessaging.Administration;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   internal interface ITessageStorage
   {
      Task<InboxBatch.Admission> SaveIncomingTessagesAsync(IReadOnlyList<TransportTessage.Incoming> tessages);

      ///<summary>Admits a tessage the endpoint sends itself, in the sender's ambient transaction, on the calling thread — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.SaveSelfSentTessage"/>.</summary>
      void SaveSelfSentTessage(TransportTessage.Incoming tessage);

      ///<summary>The asynchronous form of <see cref="SaveSelfSentTessage"/> — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.SaveSelfSentTessageAsync"/>.</summary>
      Task SaveSelfSentTessageAsync(TransportTessage.Incoming tessage);

      ///<summary>Claims the tessage for the caller's handling execution, exclusively, riding its ambient handling<br/>
      /// transaction — see <see cref="ITessagingSqlLayer.IInboxSqlLayer.TryClaimForHandlingAsync"/>. False means the tessage<br/>
      /// is not this execution's to handle, and the caller skips without touching it.</summary>
      Task<bool> TryClaimForHandlingAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken);

      ///<summary>The inbox's recovery backlog: every admitted tessage whose handling has not finished, in admission order —<br/>
      /// see <see cref="ITessagingSqlLayer.IInboxSqlLayer.GetUnhandledTessagesAsync"/>.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.UnhandledTessage>> GetUnhandledTessagesAsync(CancellationToken cancellationToken);

      ///<summary>Deletes the tessage's row in the unit of work that handles it, which it has claimed — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.DeleteHandledAsync"/>.</summary>
      Task DeleteHandledAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken);

      ///<summary>Records a failed handling attempt and the failing duration — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.RecordFailedHandlingAttemptAsync"/>. False if handling already committed.</summary>
      Task<bool> TryRecordFailedHandlingAttemptAsync(TransportTessage.Incoming tessage, HandlingFailure failure, TimeSpan failingDuration, CancellationToken cancellationToken);

      ///<summary>Marks the tessage failed, recording when, and returns that time as recorded — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.MarkAsFailedAsync"/>.</summary>
      Task<DateTime> MarkAsFailedAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken);

      ///<summary>The failed rows selected by <paramref name="query"/>, oldest mark first and ties in admission order.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken);

      ///<summary>Makes a tessage marked failed unhandled again, for a retry, returning it only to the call that changed it — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.TryMarkForRetryAsync"/>.</summary>
      Task<ITessagingSqlLayer.UnhandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken);

      ///<summary>Creates the inbox's tables if they don't exist yet, and opens the endpoint's stream to itself — see<br/>
      /// <see cref="ITessagingSqlLayer.IInboxSqlLayer.OpenSelfSendStreamAsync"/>.</summary>
      Task StartAsync();
   }
}
