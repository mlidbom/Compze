using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Endpoints.ExactlyOnce;

///<summary>
/// The exactly-once endpoint: the <see cref="Endpoint"/> whose TessageBus rung is exactly-once. Everything the best-effort
/// endpoint has, plus the durable vertical in the domain database it joins: the inbox (receiver dedup, transactional retry), the outbox
/// (durable rows, recovery backlog, per-peer exactly-once in-order delivery streams), durable peer memory, and the
/// tommand senders (<see cref="IUnitOfWorkTommandSender"/> /
/// <see cref="IIndependentTommandSender"/>). Serves all four tessage kinds
/// unconditionally.
///
/// Built from an <see cref="ExactlyOnceEndpointDeclaration{TIdentity}"/>
/// (<see cref="IExactlyOnceEndpointDeclaration.Build"/>). Which machinery carries a given tessage is decided by the tessage's type and the
/// consistency law: a send whose handler is in the roster executes inline, in the sender's execution — exactly-once by
/// construction, no delivery machinery involved — unless the handler is deferred, when the endpoint's own inbox handles it
/// once the sender has committed, and a send whose handler lives elsewhere crosses the boundary through the durable vertical.
///</summary>
public class ExactlyOnceEndpoint : Endpoint
{
   readonly IInbox _inbox;
   readonly IOutbox _outbox;
   readonly EndpointProcessLock _processLock;

   internal ExactlyOnceEndpoint(IDependencyInjectionContainer container,
                                EndpointConfiguration configuration,
                                IReadOnlyList<IEndpointAddressAnnouncer> addressAnnouncers,
                                IEndpointRegistry? endpointRegistry)
      : base(container, configuration, addressAnnouncers, endpointRegistry)
   {
      _inbox = ServiceLocator.Resolve<IInbox>();
      _outbox = ServiceLocator.Resolve<IOutbox>();
      _processLock = ServiceLocator.Resolve<EndpointProcessLock>();
   }

   private protected override string DescribeProcessLock(IReadOnlyList<Exception> reportedFailures) => _processLock.DescribeHold(reportedFailures);

   ///<summary>Registers the endpoint in the domain database's endpoint catalog and claims its process lock — see<br/>
   /// <see cref="EndpointProcessLock"/>: an endpoint runs in exactly one process at a time, asserted here, before anything<br/>
   /// else touches the database.</summary>
   private protected override async Task ClaimTheProcessLockAsync() => await _processLock.AcquireAsync().caf();

   ///<summary>Joins self-sent admissions and releases the process lock only when all writer joins succeeded. See<br/>
   /// <see cref="IInbox.StopAdmittingTessagesSentToItselfAsync"/>.</summary>
   private protected override async Task FinishProcessOwnershipAsync(bool writersJoined, Action<string> reportStopPhase)
   {
      reportStopPhase("joining the admissions of the tessages it sent itself");
      await _inbox.StopAdmittingTessagesSentToItselfAsync(unitsOfWork => reportStopPhase(WaitingForTheApplicationsOwn(unitsOfWork))).caf();
      if(writersJoined)
      {
         reportStopPhase("closing its tommand runner");
         await _inbox.CloseTommandRunnerAfterJoiningAsync().caf();
         reportStopPhase("releasing its process lock");
         await _processLock.ReleaseAsync().caf();
      }
   }

   ///<summary>The phase of the stop that waits for <paramref name="unitsOfWork"/>, units of work the application runs itself, each<br/>
   /// described by what it sent the endpoint: with what the application should do about them.</summary>
   static string WaitingForTheApplicationsOwn(IReadOnlyList<string> unitsOfWork) =>
      $"waiting for units of work that the application runs itself to end: {string.Join("; ", unitsOfWork)}. The endpoint's stop cancels and joins "
    + $"the units of work the endpoint runs, but not those the application runs itself, such as through {nameof(IIndependentLocalTypermediaNavigator)} "
    + $"or {nameof(IIndependentTommandSender)}: of those it waits for each that sent the endpoint a tessage, since it keeps its process lock until "
    + "that tessage's row is written or rolled back. Stop that work, or wait for it to end, before stopping the endpoint";

   ///<summary>The inbox listens and the outbox's durable storage initializes in the listening phase — before any endpoint in<br/>
   /// the host starts sending, so the sending phase's connection delivery streams can load their recovery backlogs from it.</summary>
   private protected override async Task StartTheDurableVerticalAsync(CancellationToken cancellationToken) => await Task.WhenAll(_inbox.StartAsync(cancellationToken), _outbox.StartAsync()).caf();

   private protected override async Task StopTheDurableVerticalAsync() => await _outbox.StopAsync().caf();

   ///<summary>Waits for the inbox to finish handling every received tessage it can, and stops its handling, before the process<br/>
   /// lock is released and the container is torn down — see <see cref="IInbox.DrainAndStopHandlingAsync"/>.</summary>
   private protected override async Task DrainTheInboxAsync(CancellationToken cancellationToken) => await _inbox.DrainAndStopHandlingAsync(cancellationToken).caf();

   private protected override CancellationTokenRegistration StopHandlingInTheInboxWhenCancelled(CancellationToken cancellationToken) => _inbox.StopHandlingWhenCancelled(cancellationToken);
}
