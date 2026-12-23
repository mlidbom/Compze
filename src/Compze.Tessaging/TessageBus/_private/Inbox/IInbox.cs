using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Administration._private;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>Registers and deduplicates incoming tessages, then dispatches them according to their handling order.<br/>
/// The retry policy determines when to mark a tessage failed. An administrator can retry it later.</summary>
interface IInbox : IInboxAdministration
{
   ///<summary>Opens storage and the tommand runner.</summary>
   Task OpenAsync(CancellationToken cancellationToken);

   ///<summary>The admitted tessages whose handling did not commit, in admission order, for <see cref="Recover"/>. Only after <see cref="OpenAsync"/>:<br/>
   /// until this process owns the tommand runner, an earlier one can still finish handling some of them.</summary>
   Task<IReadOnlyList<ITessagingSqlLayer.UnhandledTessage>> GetUnhandledTessagesAsync(CancellationToken cancellationToken);

   ///<summary>Queues <paramref name="unhandled"/>, before admitting self-sent tommands. The type of none of them can be gone.<br/>
   /// Dispatch waits for <see cref="StartHandling"/>.</summary>
   void Recover(IReadOnlyList<ITessagingSqlLayer.UnhandledTessage> unhandled);

   ///<summary>Starts dispatch after <see cref="Recover"/> and <see cref="ExactlyOnceEndpointBuilder.OnClaimed"/>.</summary>
   void StartHandling();

   Task CloseTommandRunnerAfterJoiningAsync();

   ///<summary>Registers consecutive <paramref name="tessages"/> from one sender in a single transaction and queues new<br/>
   /// admissions in stream order. Rejection throws <see cref="TessageRejectedByInboxException"/> without registering<br/>
   /// the batch. A registration failure stops the endpoint (<see cref="TessageRegistrationFailedException"/>).</summary>
   Task ReceiveAsync(IReadOnlyList<TransportTessage.Incoming> tessages);

   ///<summary>Admits a self-sent <paramref name="tommand"/> in its sender's unit of work (<see cref="Inbox.UnitOfWorkBatch"/>).<br/>
   /// The inbox queues self-sends in commit order. Admission opens after recovery and closes at the end of shutdown.<br/>
   /// Self-sends admitted during the drain wait for recovery at the next startup.</summary>
   Task AdmitSelfSentTommandAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken);

   ///<summary>The synchronous form of <see cref="AdmitSelfSentTommandAsync"/>.</summary>
   void AdmitSelfSentTommand(IAtLeastOnceTommand tommand);

   ///<summary>Rejects new self-sends and reports pending units of work through <paramref name="reportPendingUnitsOfWork"/>.<br/>
   /// Waits for their transactions to finish before the endpoint releases its process lock.</summary>
   Task CloseSelfSendAdmissionAsync(Action<IReadOnlyList<string>> reportPendingUnitsOfWork);

   ///<summary>Drains dispatchable work, stops inbox dispatch and awaits running handling attempts and changes to failure status.<br/>
   /// A cancelled drain leaves unhandled rows in admission order for recovery.</summary>
   ///<param name="cancellationToken">Ends the drain and signals handlers. The join continues until their work ends.</param>
   Task DrainAndStopHandlingAsync(CancellationToken cancellationToken);

   ///<summary>Stops dispatch and signals running handlers when <paramref name="cancellationToken"/> is canceled.<br/>
   /// Recovery queues unhandled tessages on restart. Dispose the registration after shutdown.</summary>
   CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken cancellationToken);
}
