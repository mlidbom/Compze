using System.Threading.Channels;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>A receiver admits a tevent, and the answer that tells the Sender so is lost. The receiver comes back, redeployed, no<br/>
/// longer subscribing to the tevent's type, so the Sender strands the tevent, without having recorded that the receiver admitted<br/>
/// it. Then the Sender sends the receiver a tommand. Its first delivery declares the last tessage before the tevent as its<br/>
/// predecessor, since a stranded tessage is never delivered, and the receiver, whose last admitted is the tevent, refuses it.</summary>
public class When_a_receiver_that_admitted_a_tevent_whose_answer_was_lost_returns_no_longer_subscribing_to_it : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   const int TheTevent = 1;
   const int TheTommand = 2;

   int _handledBeforeTheRedeploy;
   readonly List<int> _handledAfterTheRedeploy = [];
   IReadOnlyList<DeliveryRelay.ExactlyOnceDelivery> _deliveries = [];
   NumberedExactlyOnceTevent _tevent = null!;
   NumberedExactlyOnceTommand _tommand = null!;

   protected override async Task InitializeAsyncInternal()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      _tevent = new NumberedExactlyOnceTevent(TheTevent);
      _tommand = new NumberedExactlyOnceTommand(TheTommand);

      var beforeTheRedeploy = new TheReceiverBeforeItsRedeploy();
      var receiving = beforeTheRedeploy.Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await receiving.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(receiving.Address!);

      using(var discovery = new ControlledEndpointDiscovery())
      {
         await using var sending = new Sender().Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(discovery));
         await sending.StartAsync();
         await discovery.DiscoverAsync(sending, new ControlledEndpointDiscovery.Peer(receiving, typeof(AddTuery), relay.Address));
         var lostAnswer = relay.Interrupt(DeliveryRelay.Exchange.ExactlyOnceTessages, DeliveryRelay.At.Reply);
         await sending.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(_tevent);
         await lostAnswer.Arrived;
         _handledBeforeTheRedeploy = await beforeTheRedeploy.NextCommitAsync();
         await sending.StopAsync();
         lostAnswer.Drop();
      }
      await receiving.DisposeAsync();

      var redeployed = new TheReceiverRedeployedNoLongerSubscribingToTheTevent();
      await using var redeployedReceiving = redeployed.Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await redeployedReceiving.StartAsync();
      relay.Destination = redeployedReceiving.Address!;

      using var restartedDiscovery = new ControlledEndpointDiscovery();
      await using var restarted = new Sender().Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(restartedDiscovery));
      await restarted.StartAsync();
      await restartedDiscovery.DiscoverAsync(restarted, new ControlledEndpointDiscovery.Peer(redeployedReceiving, typeof(AddTuery), relay.Address));
      await restarted.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(_tommand);
      _handledAfterTheRedeploy.Add(await redeployed.NextCommitAsync());
      await restarted.StopAsync();
      while(redeployed.Commits.TryRead(out var handled)) _handledAfterTheRedeploy.Add(handled);
      _deliveries = relay.ExactlyOnceDeliveries;
   }

   DeliveryRelay.ExactlyOnceDelivery TheTeventsDelivery => _deliveries.Single(it => it.TessageId == _tevent.Id.Value);
   IReadOnlyList<DeliveryRelay.ExactlyOnceDelivery> TheTommandsDeliveries => [.._deliveries.Where(it => it.TessageId == _tommand.Id.Value)];

   [PCT] public void the_receiver_handled_the_tevent_before_its_redeploy() => _handledBeforeTheRedeploy.Must().Be(TheTevent);

   [PCT] public void the_tommands_first_delivery_declared_the_tessage_before_the_tevent_as_its_predecessor() =>
      TheTommandsDeliveries[0].DeclaredPredecessor.Must().Be(TheTeventsDelivery.DeclaredPredecessor);

   [PCT] public void the_tommands_last_delivery_declared_the_tevent_as_its_predecessor() =>
      TheTommandsDeliveries[^1].DeclaredPredecessor.Must().Be(TheTeventsDelivery.SequenceNumber);

   [PCT] public void the_redeployed_receiver_handled_the_tommand_and_nothing_else() => _handledAfterTheRedeploy.Must().SequenceEqual([TheTommand]);

   sealed class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderWhoseAnswerIsLost";
      public static EndpointId Id { get; } = new(Guid.Parse("4d9c4a1e-6c1f-4d4f-9b51-3f1c0f6a2e71"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   ///<summary>The receiver as each of its deployments declares it: the same endpoint, of the same name and identity.</summary>
   abstract class TheReceiver<TIdentity> : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      protected static string TheName => "RedeployedReceiver";
      protected static EndpointId TheId { get; } = new(Guid.Parse("b9e0f7a8-2b0c-4a8e-8f35-6a1d2c9e4b13"));

      readonly Channel<int> _commits = Channel.CreateUnbounded<int>();
      internal ChannelReader<int> Commits => _commits.Reader;
      internal Task<int> NextCommitAsync() => Commits.ReadAsync().AsTask().WaitAsync(Patience);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => RecordOnCommit(it.Number));
      protected void RecordOnCommit(int number) => Transaction.Current!.OnCommittedSuccessfully(() => _commits.Writer.TryWrite(number));
   }

   sealed class TheReceiverBeforeItsRedeploy : TheReceiver<TheReceiverBeforeItsRedeploy>, IEndpointIdentity
   {
      public static string Name => TheName;
      public static EndpointId Id => TheId;
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => RecordOnCommit(it.Number));
   }

   sealed class TheReceiverRedeployedNoLongerSubscribingToTheTevent : TheReceiver<TheReceiverRedeployedNoLongerSubscribingToTheTevent>, IEndpointIdentity
   {
      public static string Name => TheName;
      public static EndpointId Id => TheId;
   }
}
