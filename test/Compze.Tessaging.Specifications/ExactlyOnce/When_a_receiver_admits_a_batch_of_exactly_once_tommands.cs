using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_a_receiver_admits_a_batch_of_exactly_once_tommands() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   const byte RefusedAwaitingPredecessor = 7;
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(30);

   [PCT] public async Task it_refuses_a_gap_and_accepts_only_the_new_suffix_of_a_replay()
   {
      await StartHostAsync();
      var tommands = Enumerable.Range(1, 7).Select(it => new NumberedExactlyOnceTommand(it)).ToArray();
      var frames = Frames();
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
      await using(var client = await HandPlayedClientConnection.OpenToAsync(Receiver.Address!, timeout.Token))
      {
         await client.IntroduceAndBeAcceptedAsync(Guid.NewGuid(), 1, timeout.Token);
         await DeliverAsync(1, first: 3, last: 4, predecessor: 2, RefusedAwaitingPredecessor);
         await DeliverAsync(2, first: 1, last: 2, predecessor: 0, FramedConnectionWire.Success);
         await DeliverAsync(3, first: 1, last: 2, predecessor: 0, FramedConnectionWire.Success);
         await DeliverAsync(4, first: 2, last: 4, predecessor: 1, FramedConnectionWire.Success);
         await DeliverAsync(5, first: 6, last: 7, predecessor: 5, RefusedAwaitingPredecessor);
         await DeliverAsync(6, first: 6, last: 7, predecessor: 4, FramedConnectionWire.Success);

         async Task DeliverAsync(ulong exchange, int first, int last, int predecessor, byte expected)
         {
            await client.Stream.WriteAsync(frames.Batch(exchange, first, predecessor, tommands[(first - 1)..last]), timeout.Token);
            (await client.ReadOutcomeAsync(timeout.Token)).Must().Be((exchange, expected));
         }
      }

      await HandledGate.AwaitPassedThroughCountEqualToAsync(6, timeout: Patience);
      (await DisposeHostAsync()).Must().BeNull();
      HandledTommandNumbers.Must().SequenceEqual([1, 2, 3, 4, 6, 7]);
   }

   [PCT] public async Task a_restart_while_handling_the_second_recovers_the_unhandled_suffix_in_order_without_a_redelivery()
   {
      TheFirstTommandsFirstTryWaitsForItsCancellation = true;
      await StartHostAsync();
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
      await using(var client = await HandPlayedClientConnection.OpenToAsync(Receiver.Address!, timeout.Token))
      {
         await client.IntroduceAndBeAcceptedAsync(Guid.NewGuid(), 1, timeout.Token);
         var batch = Frames().Batch(1, 1, 0, [..Enumerable.Range(0, 100).Select(it => new NumberedExactlyOnceTommand(it))]);
         await client.Stream.WriteAsync(batch, timeout.Token);
         (await client.ReadOutcomeAsync(timeout.Token)).Must().Be((1UL, FramedConnectionWire.Success));
      }

      await TriesGate.AwaitPassedThroughCountEqualToAsync(2, timeout: Patience);
      await StopTheReceiverAsync(new CancellationToken(canceled: true));
      (await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync()).Must().BeNull();
      HandledTommandNumbers.Must().SequenceEqual([0]);
      NumbersOfTheTommandsWhoseTriesWereCancelled.Must().SequenceEqual([1]);

      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(100, timeout: Patience);
      (await DisposeHostAsync()).Must().BeNull();
      HandledTommandNumbers.Must().SequenceEqual(Enumerable.Range(0, 100));
   }

   ExactlyOnceTommandFrames Frames() =>
      new(Receiver.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(NumberedExactlyOnceTommand)).CanonicalString);
}
