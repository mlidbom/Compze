using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The Sender sends three exactly-once tommands, which the Receiver handles, with the synchronous <c>Send</c>, each in a unit of<br/>
/// work of its own: each is bound to the Receiver and saved to the outbox by synchronous commands, and delivered as one sent with<br/>
/// <c>SendAsync</c> is.</summary>
public class When_the_sender_sends_exactly_once_tommands_synchronously() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      Send(1);
      Send(2);
      Send(3);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(3, timeout: WaitTimeout.Seconds(30));
      //Disposed once no tessages are in flight, so that a tommand delivered again is seen if it is handled again.
      await DisposeHostAsync();
   }

   [PCT] public void the_receiver_handles_each_tommand_once_in_the_order_they_were_sent() =>
      HandledTommandNumbers.Must().SequenceEqual([1, 2, 3]);
}
