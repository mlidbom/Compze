using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.InternalSpecifications;

public partial class When_delivery_is_interrupted
{
   [PCT] public Task a_failed_probe_logs_a_warning_and_preserves_the_queued_tevents_in_order_until_a_successful_probe() => BestEffortAsync(queueForPeer: true);
   [PCT] public Task a_peer_not_queued_for_drops_the_queued_stream_and_sends_the_next_publish_without_a_probe() => BestEffortAsync(queueForPeer: false);

   [PCT] public async Task retiring_a_stuck_sender_reports_a_fatal_failure_and_retains_ownership_until_its_send_ends()
   {
      await using var sendersHost = CurrentTestsEndpointHost.Create();
      await using var receiversHost = CurrentTestsEndpointHost.Create();
      var sender = sendersHost.RegisterEndpoint(new Sender());
      var target = receiversHost.RegisterEndpoint(new Receiver());
      await sendersHost.StartAsync();
      await receiversHost.StartAsync();
      var map = sender.ServiceLocator.Resolve<ITypeMap>();
      var serializer = sender.ServiceLocator.Resolve<TessagingSerializer>();
      using var queues = new BestEffortTeventQueues([], [], map, new NullOpTessagesInFlightTracker());
      var sending = Signal();
      var finish = Signal();
      var posts = Posting.ForBestEffortTevents((_, _, _) => { sending.SetResult(); return finish.Task; });
      await using var connection = DeliveryStreamConnection.New(sender, target.Address!, posts, sender.ServiceLocator.Resolve<IEndpointInformationQueryTransport>(), queues);
      await connection.InitAsync(CancellationToken.None);
      connection.StartDelivery();
      var queue = queues.GetOrCreateQueue(Receiver.Id);
      queue.TryReserveSlot().Must().BeTrue();
      var position = queue.EnqueueReservedTevent(TransportTessage.Outgoing.Create(PublisherTevent.WrapTevent(new SequencedBestEffortTevent()), TessageId.New(), map, serializer));
      position.Must().NotBeNull();
      queue.Commit(position!).Must().BeTrue();
      //The router's fatal-failure reporter is independent of the test hosts that provide the real transport.
      var fatal = new FatalFailures();
      Task? retiring = null;
      try
      {
         await sending.Task.WaitAsync(TestTimeout);
         connection.BeginStoppingDelivery();
         retiring = connection.RetireAsync(fatal);
         await fatal.FirstReported.WaitAsync(TestTimeout);
         (fatal.Reported.Single() is TimeoutException).Must().BeTrue();
         fatal.Reported.Single().Message.Must().Contain(Receiver.Id.ToString());
         retiring.IsCompleted.Must().BeFalse();
      }
      finally
      {
         finish.TrySetResult();
         if(retiring != null) await retiring.WaitAsync(TestTimeout);
      }
   }

   static async Task BestEffortAsync(bool queueForPeer)
   {
      await using var sendersHost = CurrentTestsEndpointHost.Create();
      await using var receiversHost = CurrentTestsEndpointHost.Create();
      var sender = sendersHost.RegisterEndpoint(new Sender());
      var receiver = new Receiver();
      var target = receiversHost.RegisterEndpoint(receiver);
      await sendersHost.StartAsync();
      await receiversHost.StartAsync();

      var serializer = sender.ServiceLocator.Resolve<TessagingSerializer>();
      var map = sender.ServiceLocator.Resolve<ITypeMap>();
      var tracker = target.ServiceLocator.Resolve<ITessagesInFlightTracker>();
      using var queues = new BestEffortTeventQueues([], queueForPeer ? [] : [Receiver.Id], map, tracker);
      var queue = queues.GetOrCreateQueue(Receiver.Id);
      var firstInFlight = Signal();
      var failFirst = Signal();
      var posted = new ConcurrentQueue<int>();
      var numbers = new ConcurrentDictionary<TessageId, int>();
      var transport = sender.ServiceLocator.Resolve<ITransportMessagePoster>();
      var posts = Posting.ForBestEffortTevents(async (outgoing, address, token) =>
      {
         var number = numbers[outgoing.TessageId];
         posted.Enqueue(number);
         if(number == 1)
         {
            firstInFlight.SetResult();
            await failFirst.Task.WaitAsync(TestTimeout, token);
            throw PeerExchangeFailedException.FromMissingReply(address, new IOException("The in-flight tevent lost its reply."));
         }
         await transport.PostAsync(outgoing, address, token);
      });
      var probes = new DiscoveryDuringOutage(sender.ServiceLocator.Resolve<IEndpointInformationQueryTransport>());
      await using var connection = DeliveryStreamConnection.New(sender, target.Address!, posts, probes, queues, tracker: tracker);
      await connection.InitAsync(CancellationToken.None);
      connection.StartDelivery();
      try
      {
         Publish(1);
         await firstInFlight.Task.WaitAsync(TestTimeout);
         Publish(2);
         Publish(3);
         failFirst.TrySetResult();
         if(queueForPeer)
         {
            await probes.AwaitingRecovery.Task.WaitAsync(TestTimeout);
            posted.Must().SequenceEqual([1]);
            receiver.Tevents.Must().BeEmpty();
         }
         else await tracker.AwaitNoTessagesInFlightAsync(new WaitTimeout(TestTimeout));

         Publish(4);
         probes.Recover.TrySetResult();
         await tracker.AwaitNoTessagesInFlightAsync(new WaitTimeout(TestTimeout));
         receiver.Tevents.Must().SequenceEqual(queueForPeer ? [2, 3, 4] : [4]);
         posted.Must().SequenceEqual(queueForPeer ? [1, 2, 3, 4] : [1, 4]);
         probes.Probes.Must().Be(queueForPeer ? 2 : 0);
         if(queueForPeer)
         {
            var output = Xunit.TestContext.Current.TestOutputHelper!.Output;
            output.Split('\n').Must().Satisfy(lines => lines.Any(it => it.Contains(" WRN ", StringComparison.Ordinal)
                                                                   && it.Contains("Probe of endpoint", StringComparison.Ordinal)
                                                                   && it.Contains(Receiver.Id.ToString(), StringComparison.Ordinal)));
         }
      }
      finally
      {
         failFirst.TrySetResult();
         probes.Recover.TrySetResult();
      }

      void Publish(int number)
      {
         var tevent = PublisherTevent.WrapTevent(new SequencedBestEffortTevent { SequenceNumber = number });
         var outgoing = TransportTessage.Outgoing.Create(tevent, TessageId.New(), map, serializer);
         numbers[outgoing.TessageId] = number;
         queue.TryReserveSlot().Must().BeTrue();
         tracker.QueuedForBestEffortDelivery(outgoing, Receiver.Id);
         var position = queue.EnqueueReservedTevent(outgoing);
         position.Must().NotBeNull();
         queue.Commit(position!).Must().BeTrue();
      }
   }

   sealed class DiscoveryDuringOutage : IEndpointInformationQueryTransport
   {
      readonly IEndpointInformationQueryTransport _inner;
      int _queries;

      internal DiscoveryDuringOutage(IEndpointInformationQueryTransport inner) => _inner = inner;

      internal int Probes => Volatile.Read(ref _queries) - 1; //The first query establishes the connection.
      internal TaskCompletionSource AwaitingRecovery { get; } = Signal();
      internal TaskCompletionSource Recover { get; } = Signal();
      public async Task<TResult> GetAsync<TResult>(ITuery<TResult> query, EndpointAddress address, CancellationToken cancellationToken = default) where TResult : class
      {
         var queryNumber = Interlocked.Increment(ref _queries);
         if(queryNumber == 2) throw PeerExchangeFailedException.FromSendPreparationFailure("The first discovery probe failed.");
         if(queryNumber == 3)
         {
            AwaitingRecovery.SetResult();
            await Recover.Task.WaitAsync(TestTimeout, cancellationToken);
         }
         return await _inner.GetAsync(query, address, cancellationToken);
      }

      public TResult Get<TResult>(ITuery<TResult> query, EndpointAddress address, CancellationToken cancellationToken = default) where TResult : class =>
         throw new NotSupportedException("An endpoint's discovery gets asynchronously: only a pure client's synchronous Connect gets synchronously.");
   }
}
