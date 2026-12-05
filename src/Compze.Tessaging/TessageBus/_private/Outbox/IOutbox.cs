using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.Outbox;

///<summary>The endpoint's durable send side: tevents travel its <see cref="IExactlyOnceTeventDeliveryLeg"/> face; exactly-once<br/>
/// tommands are sent through <see cref="SendTransactionallyAsync"/>.</summary>
interface IOutbox : IExactlyOnceTeventDeliveryLeg
{
    Task StartAsync();
    Task StopAsync();

    ///<summary>Sends <paramref name="tommand"/> to the endpoint that handles it: binds it to that one receiver, saves its<br/>
    /// row in the caller's transaction, and has it enqueued on the receiver's live connection once that transaction commits.</summary>
    ///<remarks>The tommand binds to its one specific receiver at send, before its row is saved: every tessage between a sender and a<br/>
    /// receiver rides that pair's single ordered, receiver-deduped delivery stream, which is what makes exactly-once in-order hold by<br/>
    /// construction. (Routing at delivery time was tried and retracted: re-delivery could reach an endpoint whose inbox never saw the<br/>
    /// tommand, breaking exactly-once across handler replacement — see src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md.)<br/>
    /// The bind is a waiting send: with no bindable receiver right now — never-seen, or several remembered with none live — it waits,<br/>
    /// within the endpoint's handler-availability patience, inside the caller's unit of work. Safe to wait there: the recording that<br/>
    /// satisfies the wait (RecordAdvertisementAsync) takes no part in the caller's transaction: its reads run in none, and the<br/>
    /// advertisement save commits in a transaction of its own. Only stranding what a shrink renounced writes the domain database's<br/>
    /// outbox, so the one recording that can queue behind the caller's open<br/>
    /// transaction is a replacement that both adds the awaited type and renounces another: it lands when the blocking transaction<br/>
    /// completes, at worst the wait's own patience.</remarks>
    Task SendTransactionallyAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken);

    ///<summary>The synchronous form of <see cref="SendTransactionallyAsync"/>: the same bind, within the same patience, and the same<br/>
    /// rows, written on the calling thread.</summary>
    void SendTransactionally(IAtLeastOnceTommand tommand, CancellationToken cancellationToken);
}
