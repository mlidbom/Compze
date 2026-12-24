using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>A receiver has received tommand 1. It then admits tommand 2 and tevents 3 and 4 in one exchange, whose acknowledgement is lost, and<br/>
/// comes back redeployed, no longer subscribing to the tevents. So the Sender strands the two tevents, without knowing that the receiver has<br/>
/// them, and delivers tommand 2 again. Then it sends more tommands, while the outbox's cleanup deletes what was received.</summary>
public class When_tessages_follow_stranded_tevents_that_the_receiver_had_admitted : RedeployedReceiverSpecification
{
   readonly RunningFakeTimeProvider _sendersClock = new();
   readonly ControlledEndpointDiscovery _discovery = new();
   readonly UnsubscribedReceiver _redeployed = new();
   IDependencyInjectionContainer _root = null!;
   DeliveryRelay _relay = null!;
   ExactlyOnceEndpoint _redeployedReceiver = null!;
   ExactlyOnceEndpoint _sender = null!;
   IReadOnlyList<int> _handledBeforeRedeployment = [];

   protected override async Task InitializeAsyncInternal()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      _root = builder.Build();

      await LoseTheReplyToTommand2AndTevents3And4Async();

      _redeployedReceiver = _redeployed.Build(_root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await _redeployedReceiver.StartAsync();
      _relay.Destination = _redeployedReceiver.Address!;
      _sender = new Sender(_sendersClock).Build(_root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(_discovery));
      await _sender.StartAsync();
      await _discovery.DiscoverAsync(_sender, new ControlledEndpointDiscovery.Peer(_redeployedReceiver, typeof(AddTuery), _relay.Address));
   }

   async Task LoseTheReplyToTommand2AndTevents3And4Async()
   {
      var originalReceiver = new SubscribedReceiver();
      await using var receiving = originalReceiver.Build(_root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await receiving.StartAsync();
      _relay = await DeliveryRelay.StartAsync(receiving.Address!);

      using var discovery = new ControlledEndpointDiscovery();
      await using var sending = new Sender(_sendersClock).Build(_root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(discovery));
      await sending.StartAsync();
      await discovery.DiscoverAsync(sending, new ControlledEndpointDiscovery.Peer(receiving, typeof(AddTuery), _relay.Address));
      await SendAsync(sending, 1);
      var first = await originalReceiver.NextCommitAsync();
      await SendersDatabase.AwaitCleanupLeavingAsync(UnsubscribedReceiver.Id, _sendersClock, "1 received");

      var lostReply = _relay.Interrupt(DeliveryRelay.Exchange.ExactlyOnceTessages, DeliveryRelay.At.Reply);
      await sending.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NumberedExactlyOnceTommand(2));
         await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new NumberedExactlyOnceTevent(3));
         await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new NumberedExactlyOnceTevent(4));
      });
      await lostReply.Arrived;
      _handledBeforeRedeployment = [first, await originalReceiver.NextCommitAsync(), await originalReceiver.NextCommitAsync(), await originalReceiver.NextCommitAsync()];
      await sending.StopAsync();
      lostReply.Drop();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_sender != null!) await _sender.DisposeAsync();
      if(_redeployedReceiver != null!) await _redeployedReceiver.DisposeAsync();
      if(_relay != null!) await _relay.DisposeAsync();
      _discovery.Dispose();
      await _root.DisposeAsync();
      _sendersClock.Dispose();
   }

   IReservedDatabase SendersDatabase => _root.RootResolver.Resolve<IDbPool>().GetDatabase(Sender.Id.ToString());

   static Task SendAsync(ExactlyOnceEndpoint sender, int number) => sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new NumberedExactlyOnceTommand(number));

   ///<summary>The Sender doesn't know that the receiver has the two tevents until the receiver rejects what follows them.</summary>
   [PCT] public async Task the_outbox_stores_the_last_tommand_received_and_the_two_tevents_none_recorded_as_received()
   {
      _handledBeforeRedeployment.Must().SequenceEqual([1, 2, 3, 4]);
      await SendersDatabase.AwaitCleanupLeavingAsync(UnsubscribedReceiver.Id, _sendersClock, "2 received", "3 stranded", "4 stranded");
   }

   public class and_the_sender_sends_a_tommand_once_the_outbox_is_cleaned_up : When_tessages_follow_stranded_tevents_that_the_receiver_had_admitted
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendersDatabase.AwaitCleanupLeavingAsync(UnsubscribedReceiver.Id, _sendersClock, "2 received", "3 stranded", "4 stranded");
         await SendAsync(_sender, 5);
         _handled.Add(await _redeployed.NextCommitAsync());
      }

      readonly List<int> _handled = [];

      ///<summary>That is how the Sender learns that the receiver has the last of the two tevents, and nothing tells it of the other.</summary>
      [PCT] public void its_first_delivery_declares_tommand_2_as_its_predecessor_and_its_last_the_last_of_the_tevents() =>
         _relay.ExactlyOnceDeliveries.Where(it => it.SequenceNumber == 5).Select(it => it.DeclaredPredecessor).Must().SequenceEqual([2L, 4L]);

      [PCT] public async Task the_cleanup_then_deletes_all_but_the_two_tevents_and_that_tommand() =>
         await SendersDatabase.AwaitCleanupLeavingAsync(UnsubscribedReceiver.Id, _sendersClock, "3 stranded", "4 stranded and received", "5 received");

      public class and_two_more_once_the_outbox_is_cleaned_up_again : and_the_sender_sends_a_tommand_once_the_outbox_is_cleaned_up
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await SendersDatabase.AwaitCleanupLeavingAsync(UnsubscribedReceiver.Id, _sendersClock, "3 stranded", "4 stranded and received", "5 received");
            await SendAsync(_sender, 6);
            await SendAsync(_sender, 7);
            await SendersDatabase.AwaitCleanupLeavingAsync(UnsubscribedReceiver.Id, _sendersClock, "3 stranded", "4 stranded and received", "7 received");
            await _sender.StopAsync();
            await _redeployedReceiver.StopAsync();
            while(_redeployed.Commits.TryRead(out var handled)) _handled.Add(handled);
         }

         [PCT] public void the_receiver_has_handled_each_tommand_sent_since_its_redeploy_once_and_in_order_and_nothing_else() => _handled.Must().SequenceEqual([5, 6, 7]);
      }
   }
}
