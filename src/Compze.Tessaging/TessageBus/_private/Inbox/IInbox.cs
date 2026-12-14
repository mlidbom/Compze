using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Administration._private;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The receiving half of the endpoint's exactly-once Tessaging pipeline: arriving tessages are registered here by the<br/>
/// endpoint's transport request handling, persisted and deduped, then handled transactionally, one at a time in the order<br/>
/// they arrived: a tessage whose handling fails is tried again for as long as the endpoint's<br/>
/// <see cref="RetryPolicy"/> allow, then marked failed, and waits for an administrator to retry it.</summary>
interface IInbox : IInboxAdministration
{
   ///<summary>Opens the inbox, which handles nothing yet: its storage, its tommand runner, the recovery scan, which takes what the<br/>
   /// endpoint's previous process left unhandled into the line, and the admission of the tommands the endpoint sends itself, which take<br/>
   /// their places behind those. <see cref="StartHandling"/> starts the handling.</summary>
   Task OpenAsync(CancellationToken cancellationToken);

   ///<summary>Starts handling what the line holds, in its order, and what arrives: once the endpoint's work when claimed has run, which<br/>
   /// may send the endpoint tommands too (<see cref="Endpoints.ExactlyOnce.ExactlyOnceEndpointBuilder.WhenClaimed"/>). Called once the inbox<br/>
   /// is open (<see cref="OpenAsync"/>).</summary>
   void StartHandling();

   Task CloseTommandRunnerAfterJoiningAsync();

   ///<summary>Registers <paramref name="tessage"/>, which arrived for the endpoint, and takes it into the handling order unless the<br/>
   /// inbox has it already. Throws a <see cref="TessageRefusedByTheInboxException"/> when it refuses the tessage without<br/>
   /// registering it. A failure to register it is fatal, and stops the endpoint: see<br/>
   /// <see cref="TessageRegistrationFailedException"/>.</summary>
   Task ReceiveAsync(TransportTessage.InComing tessage);

   ///<summary>Registers <paramref name="tessages"/>, consecutive members of one sender's delivery stream that arrived for the endpoint<br/>
   /// together, as one: in one transaction, and takes those it doesn't have already into the handling order, in their order. It<br/>
   /// registers them all, apart from those it has already, or refuses them all, as <see cref="ReceiveAsync(TransportTessage.InComing)"/><br/>
   /// refuses one.</summary>
   Task ReceiveAsync(IReadOnlyList<TransportTessage.InComing> tessages);

   ///<summary>Admits <paramref name="tommand"/>, which the endpoint sends itself, in its sender's unit of work: its row is written<br/>
   /// as the sender prepares to commit, and commits with it (<see cref="Inbox.AdmissionsOfAUnitOfWork"/>). Once the sender has<br/>
   /// committed, the inbox handles it in a unit of work of its own, as it handles a tommand another endpoint sent. The endpoint's<br/>
   /// sends to itself are handled in the order their senders committed.</summary>
   ///<remarks>Refused before the inbox has opened, since what the endpoint's previous process left unhandled must take its<br/>
   /// place in the line first, being older, and once the endpoint's stop has ended (<see cref="StopAdmittingTessagesSentToItselfAsync"/>),<br/>
   /// since its next process may then own the inbox. One sent once the stop has begun is admitted, and waits for the next start.</remarks>
   Task AdmitTommandSentToItselfAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken);

   ///<summary>The synchronous form of <see cref="AdmitTommandSentToItselfAsync"/>.</summary>
   void AdmitTommandSentToItself(IAtLeastOnceTommand tommand);

   ///<summary>Refuses the tommands the endpoint sends itself from now on (<see cref="AdmitTommandSentToItselfAsync"/>), and waits<br/>
   /// for those being admitted until their senders' transactions end, telling <paramref name="reportTheUnitsOfWorkItWaitsFor"/><br/>
   /// which units of work those are, each described by what it sent the endpoint, unless there are none. Called as the<br/>
   /// endpoint's stop ends, before its process lock can be released, so that no tommand the endpoint sends itself commits once its<br/>
   /// next process may own the inbox, behind what that process has already taken into its line.</summary>
   Task StopAdmittingTessagesSentToItselfAsync(Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor);

   ///<summary>Drains dispatchable work, stops inbox dispatch and joins every running try and failed-mark change.<br/>
   /// A cancelled drain leaves unhandled rows in admission order for recovery.</summary>
   ///<param name="cancellationToken">Ends the drain and signals handlers. The join continues until their work ends.</param>
   Task DrainAndStopHandlingAsync(CancellationToken cancellationToken);

   ///<summary>Stops handling the moment <paramref name="cancellationToken"/> is cancelled, or at once if it already is: nothing<br/>
   /// more is dispatched, and the token the running tries' handlers were handed is cancelled. What isn't handled is left for<br/>
   /// the recovery scan at the endpoint's next start. Dispose the registration once the stop it serves has ended.</summary>
   CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken cancellationToken);
}
