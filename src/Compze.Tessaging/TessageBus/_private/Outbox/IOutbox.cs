using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.Outbox;

///<summary>The endpoint's durable send side: tevents travel its <see cref="IExactlyOnceTeventDeliveryLeg"/> face; exactly-once<br/>
/// tommands are sent through <see cref="SendTransactionallyAsync"/>.</summary>
interface IOutbox : IExactlyOnceTeventDeliveryLeg
{
    Task StartAsync();
    Task StopAsync();

    ///<summary>Sends <paramref name="tommand"/> to the endpoint that handles it: binds it to that one receiver, writes its row in the<br/>
    /// caller's transaction just before it commits (<see cref="Outbox.UnitOfWorkBatch"/>), and has it enqueued on the receiver's<br/>
    /// live connection once that transaction commits.</summary>
    ///<remarks>The tommand binds to its one specific receiver at send, before its row is saved: every tessage between a sender and a<br/>
    /// receiver rides that pair's single ordered, receiver-deduped delivery stream, which is what makes exactly-once in-order hold by<br/>
    /// construction. (Routing at delivery time was tried and retracted: re-delivery could reach an endpoint whose inbox never saw the<br/>
    /// tommand, breaking exactly-once across handler replacement — see src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md.)<br/>
    /// If no receiver is known, or multiple receivers are known and none connected, binding waits up to the handler<br/>
    /// availability timeout. Recording an advertisement runs outside the caller's transaction. Only stranding tessages<br/>
    /// the peer no longer serves writes to the outbox, and the caller writes no outbox rows until just before commit.<br/>
    /// Advertisement updates can therefore complete while the sender waits.</remarks>
    Task SendTransactionallyAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken);

    ///<summary>The synchronous form of <see cref="SendTransactionallyAsync"/>: the same bind, within the same timeout, on the calling<br/>
    /// thread.</summary>
    void SendTransactionally(IAtLeastOnceTommand tommand, CancellationToken cancellationToken);
}
