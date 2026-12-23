using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>A sender's connection to the receiver breaks while the receiver's inbox has admitted a tessage and not yet taken it<br/>
/// into its handling order. The sender delivers the tessage again on a new connection, which the receiver serves while the first<br/>
/// delivery is still being registered, and once that redelivery is acknowledged, the sender delivers the next tessage of its<br/>
/// stream. The receiver handles, and observes, the tessage before its successor all the same.</summary>
///<remarks>The inbox cannot distinguish redelivery on a new connection from any delivery that arrives while another is registered, so<br/>
/// the specification delivers to the inbox directly, as the transport does, holding the first delivery where its admission has<br/>
/// committed.</remarks>
public abstract class When_a_sender_delivers_a_tessage_again_while_the_inbox_registers_its_first_delivery : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

   ///<summary>How long the specification gives the inbox to acknowledge the redelivery while the first delivery is held. It<br/>
   /// mustn't acknowledge it, however long it is given.</summary>
   static readonly TimeSpan RedeliveryAcknowledgementTimeout = TimeSpan.FromMilliseconds(100);

   readonly IThreadGate _firstAdmissionCommitGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "FirstAdmissionCommit");
   readonly EndpointId _sender = new(Guid.NewGuid());
   private protected readonly Receiver ReceivingEndpoint = new();
   TestingEndpointHost? _host;
   AdministrationTeventDispatcher? _administration;
   Inbox? _inbox;
   Inbox.HandlerExecutionEngine? _engine;
   ITypeMap _typeMap = null!;
   TessagingSerializer _serializer = null!;

   protected bool WasRedeliveryAcknowledgedDuringFirstDelivery { get; private set; }
   protected TessageId FirstId { get; private set; } = null!;
   protected TessageId SuccessorId { get; private set; } = null!;

   ///<summary>A new tessage of the sender's stream to the receiver: what travels, which for a tevent is its publisher wrapper,<br/>
   /// and its identity.</summary>
   private protected abstract (ITessage Travelling, TessageId Id) CreateStreamTessage();

   protected override async Task InitializeAsyncInternal()
   {
      var (first, firstId) = CreateStreamTessage();
      var (successor, successorId) = CreateStreamTessage();
      (FirstId, SuccessorId) = (firstId, successorId);
      await OpenReceiverInboxAsync();

      //Off this thread: the first delivery may run synchronously all the way into its commit, where the hold of an observed
      //tevent blocks the thread it runs on, and this thread must go on to wait for it there.
      var firstDelivery = Task.Run(() => DeliverAsync(first, firstId, sequenceNumber: 1));
      await _firstAdmissionCommitGate.AwaitQueueLengthEqualToAsync(1);
      //After confirmation that the inbox already has the tessage, the sender goes on to the next.
      var redeliveryAndSuccessor = Task.Run(async () =>
      {
         await DeliverAsync(first, firstId, sequenceNumber: 1);
         await DeliverAsync(successor, successorId, sequenceNumber: 2);
      });
      try { WasRedeliveryAcknowledgedDuringFirstDelivery = await redeliveryAndSuccessor.CompletesWithinAsync(RedeliveryAcknowledgementTimeout); }
      finally { _firstAdmissionCommitGate.Open(); }

      await Task.WhenAll(firstDelivery, redeliveryAndSuccessor).WaitAsync(TestTimeout);
      await ReceivingEndpoint.BothHandled.Task.WaitAsync(TestTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _firstAdmissionCommitGate.Open();
      if(_administration != null) await _administration.StopAsync();
      if(_inbox != null) await _inbox.DisposeAsync();
      if(_engine != null) await _engine.DisposeAsync();
      if(_host != null) await _host.DisposeAsync();
   }

   ///<summary>The receiver's inbox, built as the endpoint builds it, over the endpoint's storage seen through<br/>
   /// <see cref="FirstDeliveryCommitGateStorage"/>.</summary>
   async Task OpenReceiverInboxAsync()
   {
      _host = MatrixEndpointHost.Create();
      var resolver = _host.RegisterEndpoint(ReceivingEndpoint).ServiceLocator;
      _typeMap = resolver.Resolve<ITypeMap>();
      _serializer = resolver.Resolve<TessagingSerializer>();
      _administration = resolver.Resolve<AdministrationTeventDispatcher>();
      var runner = resolver.Resolve<ITaskRunner>();
      var storage = new FirstDeliveryCommitGateStorage(resolver.Resolve<Inbox.ITessageStorage>(), FirstId, _firstAdmissionCommitGate);
      _engine = new Inbox.HandlerExecutionEngine(new NullOpTessagesInFlightTracker(), resolver.Resolve<TessageHandlerExecutor>(),
         resolver.Resolve<TessageHandlerMap>(), resolver.Resolve<OrderingPartitioner>(), resolver.Resolve<IScopeFactory>(), storage, runner,
         resolver.Resolve<RetryPolicy>(), _administration, Receiver.Id, resolver.Resolve<InboxClock>());
      _inbox = new Inbox(_engine, storage, resolver.Resolve<TeventObservationDispatcher>(), _administration, runner, _typeMap, _serializer,
         resolver.Resolve<FatalFailures>(), resolver.Resolve<EndpointConfiguration>());
      await _inbox.OpenAsync(CancellationToken.None);
      _inbox.Recover(await _inbox.GetUnhandledTessagesAsync(CancellationToken.None));
      _inbox.StartHandling();
   }

   ///<summary>Delivers <paramref name="tessage"/> to the inbox as the transport does: acknowledged on admission.</summary>
   Task DeliverAsync(ITessage tessage, TessageId id, long sequenceNumber)
   {
      var travelling = TransportTessage.Outgoing.Create(tessage, id, _typeMap, _serializer);
      return _inbox!.ReceiveAsync([new TransportTessage.Incoming(travelling.Body, travelling.Type.CanonicalString, id, _typeMap, _serializer,
                                                                 new DeliveryStreamPosition(_sender, sequenceNumber, predecessorSequenceNumber: sequenceNumber - 1))]);
   }

   public class of_an_exactly_once_tommand : When_a_sender_delivers_a_tessage_again_while_the_inbox_registers_its_first_delivery
   {
      private protected override (ITessage Travelling, TessageId Id) CreateStreamTessage()
      {
         var tommand = new OrderedTommand();
         return (tommand, tommand.Id);
      }

      [PCT] public void the_redelivery_is_not_acknowledged_while_the_first_delivery_is_held() => WasRedeliveryAcknowledgedDuringFirstDelivery.Must().BeFalse();
      [PCT] public void the_receiver_handles_the_tommand_once_and_before_its_successor() => ReceivingEndpoint.Handled.Must().SequenceEqual([FirstId, SuccessorId]);
   }

   public class of_an_exactly_once_tevent_the_receiver_observes : When_a_sender_delivers_a_tessage_again_while_the_inbox_registers_its_first_delivery
   {
      private protected override (ITessage Travelling, TessageId Id) CreateStreamTessage()
      {
         var tevent = new OrderedTevent();
         return (PublisherTevent.WrapTevent(tevent), tevent.Id);
      }

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await ReceivingEndpoint.BothObserved.Task.WaitAsync(TestTimeout);
      }

      [PCT] public void the_redelivery_is_not_acknowledged_while_the_first_delivery_is_held() => WasRedeliveryAcknowledgedDuringFirstDelivery.Must().BeFalse();
      [PCT] public void the_receiver_handles_the_tevent_once_and_before_its_successor() => ReceivingEndpoint.Handled.Must().SequenceEqual([FirstId, SuccessorId]);
      [PCT] public void the_receiver_observes_the_tevent_once_and_before_its_successor() => ReceivingEndpoint.Observed.Must().SequenceEqual([FirstId, SuccessorId]);
   }

   ///<summary>The endpoint's storage, except that it holds the first delivery of one tessage at a gate where its admission has<br/>
   /// committed: where the inbox has saved it, and not yet queued it for the observers nor taken it into the handling order.</summary>
   sealed class FirstDeliveryCommitGateStorage : Inbox.ITessageStorage
   {
      readonly Inbox.ITessageStorage _inner;
      readonly TessageId _held;
      readonly IThreadGate _gate;
      int _heldTessageDeliveryCount;

      internal FirstDeliveryCommitGateStorage(Inbox.ITessageStorage inner, TessageId held, IThreadGate gate)
      {
         _inner = inner;
         _held = held;
         _gate = gate;
      }

      public async Task<InboxBatch.Admission> SaveIncomingTessagesAsync(IReadOnlyList<TransportTessage.Incoming> tessages)
      {
         if(tessages[0].TessageId != _held || Interlocked.Increment(ref _heldTessageDeliveryCount) != 1) return await _inner.SaveIncomingTessagesAsync(tessages);

         //The inbox admits a tevent it observes in a transaction of its own, which commits after this returns, and on whose
         //thread the completion callback runs.
         if(Transaction.Current is {} inboxTransaction)
         {
            inboxTransaction.TransactionCompleted += (_, _) => _gate.AwaitPassThrough();
            return await _inner.SaveIncomingTessagesAsync(tessages);
         }

         var result = await _inner.SaveIncomingTessagesAsync(tessages);
         await _gate.AwaitPassThroughAsync();
         return result;
      }

      public Task StartAsync() => _inner.StartAsync();
      public void SaveSelfSentTessage(TransportTessage.Incoming tessage) => _inner.SaveSelfSentTessage(tessage);
      public Task SaveSelfSentTessageAsync(TransportTessage.Incoming tessage) => _inner.SaveSelfSentTessageAsync(tessage);
      public Task<bool> TryClaimForHandlingAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken) => _inner.TryClaimForHandlingAsync(tessage, cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.UnhandledTessage>> GetUnhandledTessagesAsync(CancellationToken cancellationToken) => _inner.GetUnhandledTessagesAsync(cancellationToken);
      public Task DeleteHandledAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken) => _inner.DeleteHandledAsync(tessage, cancellationToken);
      public Task<bool> TryRecordFailedHandlingAttemptAsync(TransportTessage.Incoming tessage, Administration.HandlingFailure failure, TimeSpan failingDuration, CancellationToken cancellationToken) => _inner.TryRecordFailedHandlingAttemptAsync(tessage, failure, failingDuration, cancellationToken);
      public Task<DateTime> MarkAsFailedAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken) => _inner.MarkAsFailedAsync(tessage, cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken) => _inner.GetFailedTessagesAsync(query, cancellationToken);
      public Task<ITessagingSqlLayer.UnhandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken) => _inner.TryMarkForRetryAsync(tessageId, cancellationToken);
   }

   private protected sealed class Receiver : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "RedeliveredWhileRegistering";
      public static EndpointId Id { get; } = new(Guid.Parse("52e3dd3d-eba4-45db-bc6f-6b6df9c4e74c"));

      internal ConcurrentQueue<TessageId> Handled { get; } = new();
      internal ConcurrentQueue<TessageId> Observed { get; } = new();
      internal TaskCompletionSource BothHandled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource BothObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((OrderedTommand tommand, IUnitOfWorkResolver work) => HandleAsync(tommand.Id, work));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IOrderedTevent.Published tevent, IUnitOfWorkResolver work) => HandleAsync(tevent.Id, work));

      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent((IOrderedTevent.Published tevent, IScopeResolver _) => Record(tevent.Id, Observed, BothObserved));

      Task HandleAsync(TessageId id, IUnitOfWorkResolver work)
      {
         work.OnCommittedSuccessfully(() => Record(id, Handled, BothHandled));
         return Task.CompletedTask;
      }

      static void Record(TessageId id, ConcurrentQueue<TessageId> recorded, TaskCompletionSource both)
      {
         recorded.Enqueue(id);
         if(recorded.Count == 2) both.TrySetResult();
      }
   }
}
