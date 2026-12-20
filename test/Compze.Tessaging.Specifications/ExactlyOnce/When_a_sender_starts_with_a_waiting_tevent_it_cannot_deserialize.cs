using System.Threading.Channels;
using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Administration;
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

///<summary>A Sender publishes an exactly-once tevent while its Receiver is down, and stops with the tevent waiting in its outbox. It<br/>
/// starts again unable to deserialize the tevent, as a deployment that changed the tevent's class might be, and the Receiver starts<br/>
/// again too. The Sender delivers the tevent as it stored it: it has no need to read it. The tevent's first deserialization fails<br/>
/// wherever it is made, so the Receiver, the first to read it, marks it failed at its first handling attempt, and handles it once it is retried.</summary>
public class When_a_sender_starts_with_a_waiting_tevent_it_cannot_deserialize : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
   const int PublishedTeventNumber = 1;

   TessageId _teventId = null!;
   TessageId _failedTessage = null!;
   int _handledTevents;

   protected override async Task InitializeAsyncInternal()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();

      //The Sender discovers the Receiver and records its subscription, and publishes once the Receiver is down.
      var originalReceiver = new ReceiverDeclaration();
      var receiving = originalReceiver.Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await receiving.StartAsync();
      using(var discovery = new ControlledEndpointDiscovery())
      {
         await using var sending = new Sender().Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(discovery));
         await sending.StartAsync();
         await discovery.DiscoverAsync(sending, new ControlledEndpointDiscovery.Peer(receiving, typeof(AddTuery)));
         await receiving.DisposeAsync();
         var tevent = NumberedExactlyOnceTevent.CreateWithFirstDeserializationFailure(PublishedTeventNumber);
         _teventId = tevent.Id;
         await sending.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);
         await sending.StopAsync();
      }

      var receiver = new ReceiverDeclaration();
      await using var receivingAgain = receiver.Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment());
      await receivingAgain.StartAsync();
      using var restartedDiscovery = new ControlledEndpointDiscovery();
      await using var restarted = new Sender().Build(root.CreateCloneContainerBuilder(), new DiscoveryEnvironment(restartedDiscovery));
      await restarted.StartAsync();
      await restartedDiscovery.DiscoverAsync(restarted, new ControlledEndpointDiscovery.Peer(receivingAgain, typeof(AddTuery)));
      _failedTessage = await receiver.NextMarkedFailedAsync();
      var administration = receivingAgain.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint;
      var failedTevent = (await administration.GetAsync(EndpointAdministration.FailedTessages)).FailedTessages.Single();
      await administration.PostAsync(failedTevent.Retry._assert().NotNull());
      _handledTevents = await receiver.NextCommitAsync();
   }

   [PCT] public void the_receiver_received_the_tevent_and_marked_it_failed_at_its_first_handling_attempt() => _failedTessage.Must().Be(_teventId);
   [PCT] public void the_receiver_handled_the_tevent_once_it_was_retried() => _handledTevents.Must().Be(PublishedTeventNumber);

   sealed class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "SenderOfABacklog";
      public static EndpointId Id { get; } = new(Guid.Parse("6f7d2c1a-9b3e-4a58-8d21-0e4c7b9a5f36"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   ///<summary>A Receiver that handles the tevent and doesn't observe it, so that it reads it only to handle it: the handling attempt that fails to<br/>
   /// deserialize it marks it failed.</summary>
   sealed class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "ReceiverOfABacklog";
      public static EndpointId Id { get; } = new(Guid.Parse("c2a9e4b7-3d18-4f6c-a05e-7b1d9e3c2f84"));

      readonly Channel<int> _commits = Channel.CreateUnbounded<int>();
      readonly Channel<TessageId> _markedFailed = Channel.CreateUnbounded<TessageId>();
      internal Task<int> NextCommitAsync() => _commits.Reader.ReadAsync().AsTask().WaitAsync(TestTimeout);
      internal Task<TessageId> NextMarkedFailedAsync() => _markedFailed.Reader.ReadAsync().AsTask().WaitAsync(TestTimeout);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((INumberTevent.Published it, IUnitOfWorkResolver _) => Transaction.Current!.OnCommittedSuccessfully(() => _commits.Writer.TryWrite(it.Number)));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((ITessageMarkedFailed marked, IScopeResolver _) =>
          {
             _markedFailed.Writer.TryWrite(marked.TessageId);
             return Task.CompletedTask;
          });
   }
}
