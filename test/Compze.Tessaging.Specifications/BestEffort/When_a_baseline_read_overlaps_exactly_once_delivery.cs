using System.Threading.Channels;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tessaging.Specifications.BestEffort;

public class When_a_baseline_read_overlaps_exactly_once_delivery
{
   [PCT] public async Task a_lost_admission_reply_and_sender_restart_keep_the_bound_receiver_and_its_commit_order()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      var original = new OriginalReceiver();
      var replacement = new OtherReceiver();
      await using var receiving = original.Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await using var competing = replacement.Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await receiving.StartAsync();
      await competing.StartAsync();
      await using var relay = await DeliveryRelay.StartAsync(receiving.Address!);

      using(var discovery = new ControlledEndpointDiscovery())
      {
         await using var sending = new Sender().Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(discovery));
         await sending.StartAsync();
         await discovery.DiscoverAsync(sending, new ControlledEndpointDiscovery.Peer(receiving, typeof(AddTuery), relay.Address));
         await original.BaselineStarted.Task.WaitAsync(BaselineTopology.Patience);
         var lostReply = relay.Interrupt(DeliveryRelay.Exchange.ExactlyOnceTommand, DeliveryRelay.At.Reply);
         await sending.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new NumberedExactlyOnceTommand(1));
         await lostReply.Arrived;
         (await original.NextCommitAsync()).Must().Be(1);
         await sending.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new NumberedExactlyOnceTevent(2));
         await sending.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new NumberedExactlyOnceTommand(3));
         await sending.StopAsync();
         lostReply.Drop();
      }

      using var restartedDiscovery = new ControlledEndpointDiscovery();
      await using var restarted = new Sender().Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(restartedDiscovery));
      await restarted.StartAsync();
      await restartedDiscovery.DiscoverAsync(restarted, new ControlledEndpointDiscovery.Peer(competing, typeof(TheAnswerTuery)));
      await restartedDiscovery.DiscoverAsync(restarted, new ControlledEndpointDiscovery.Peer(receiving, typeof(AddTuery), relay.Address));
      (await original.NextCommitAsync()).Must().Be(2);
      (await original.NextCommitAsync()).Must().Be(3);
      original.Commits.TryRead(out _).Must().BeFalse();
      replacement.Commits.TryRead(out _).Must().BeFalse();
   }

   sealed class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => nameof(Sender);
      public static EndpointId Id { get; } = new(Guid.Parse("ba6cd566-c0a0-479b-94bf-950fd14ebc09"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   abstract class Receiver<TIdentity> : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      readonly Channel<int> _commits = Channel.CreateUnbounded<int>();
      internal ChannelReader<int> Commits => _commits.Reader;
      internal Task<int> NextCommitAsync() => Commits.ReadAsync().AsTask().WaitAsync(BaselineTopology.Patience);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((NumberedExactlyOnceTommand it, IUnitOfWorkResolver _) => RecordOnCommit(it.Number));
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((INumberedExactlyOnceTevent it, IUnitOfWorkResolver _) => RecordOnCommit(it.Number));
      void RecordOnCommit(int number) => Transaction.Current!.OnCommittedSuccessfully(() => _commits.Writer.TryWrite(number));
   }

   sealed class OriginalReceiver : Receiver<OriginalReceiver>, IEndpointIdentity
   {
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
      public static string Name => nameof(OriginalReceiver);
      public static EndpointId Id { get; } = new(Guid.Parse("c6ada44c-e6e3-40af-90be-ed835515046e"));
      internal TaskCompletionSource BaselineStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(Sender.Id, (_, stopping) =>
         {
            BaselineStarted.TrySetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, stopping);
         });
   }

   sealed class OtherReceiver : Receiver<OtherReceiver>, IEndpointIdentity
   {
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((TheAnswerTuery _) => new NumberResource());
      public static string Name => nameof(OtherReceiver);
      public static EndpointId Id { get; } = new(Guid.Parse("b11671be-f09f-4f34-a35a-e78bea67bbb7"));
   }
}
