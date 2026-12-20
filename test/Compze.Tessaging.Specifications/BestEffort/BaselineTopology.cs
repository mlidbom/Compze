using System.Threading.Channels;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>Two independently discovering endpoints. Each baseline callback reads the publisher through its public tuery.</summary>
sealed class BaselineTopology : IAsyncDisposable
{
   internal static EndpointId PublisherId => Publisher.Id;
   internal static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);
   internal ControlledEndpointDiscovery PublisherDiscovery { get; } = new();
   internal ControlledEndpointDiscovery SubscriberDiscovery { get; } = new();
   readonly Channel<int> _reads = Channel.CreateUnbounded<int>();
   readonly Channel<int> _tevents = Channel.CreateUnbounded<int>();
   internal ChannelReader<int> Reads => _reads.Reader;
   internal ChannelReader<int> Tevents => _tevents.Reader;
   internal TaskCompletionSource<int> OtherRegistration { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _unrelatedRegistration = new(TaskCreationOptions.RunContinuationsAsynchronously);
   internal Task UnrelatedRegistration => _unrelatedRegistration.Task;
   internal BestEffortEndpoint Sending { get; private set; }
   internal BestEffortEndpoint Receiving { get; private set; }
   internal volatile int State;
   internal Func<int, CancellationToken, Task>? DuringRead { get; set; }

   readonly TimeProvider? _publisherClock;
   readonly bool _queueWhileDown;
   readonly bool _registerOtherCallbacks;
   int _failNextBaselineTuery;
   internal TaskCompletionSource FailedBaselineTuery { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
   internal void FailNextBaselineTuery() => Interlocked.Exchange(ref _failNextBaselineTuery, 1);

   internal BaselineTopology(bool queueWhileDown = false, bool registerOtherCallbacks = true, TimeProvider? publisherClock = null)
   {
      _queueWhileDown = queueWhileDown;
      _registerOtherCallbacks = registerOtherCallbacks;
      _publisherClock = publisherClock;
      Sending = BuildPublisher();
      Receiving = BuildSubscriber();
   }

   BestEffortEndpoint BuildPublisher() => new Publisher(this, _queueWhileDown).Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment(PublisherDiscovery));
   BestEffortEndpoint BuildSubscriber() => new Subscriber(this).Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment(SubscriberDiscovery));

   internal async Task RestartPublisherAsync()
   {
      await Sending.DisposeAsync();
      Sending = BuildPublisher();
      await Sending.StartAsync();
      await SubscriberDiscovery.DiscoverAsync(Receiving, new ControlledEndpointDiscovery.Peer(Sending, typeof(TheAnswerTuery)));
   }

   internal async Task RestartSubscriberAsync()
   {
      await Receiving.DisposeAsync();
      Receiving = BuildSubscriber();
      await Receiving.StartAsync();
   }

   internal async Task StartAsync()
   {
      await Sending.StartAsync();
      await Receiving.StartAsync();
      await SubscriberDiscovery.DiscoverAsync(Receiving, new ControlledEndpointDiscovery.Peer(Sending, typeof(TheAnswerTuery)));
   }

   internal Task ConnectPublisherAsync(EndpointAddress? address = null) => PublisherDiscovery.DiscoverAsync(Sending, new ControlledEndpointDiscovery.Peer(Receiving, typeof(AddTuery), address));
   internal async Task<int> ReadPublisherAsync() => (await Receiving.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TheAnswerTuery())).Value;
   internal Task<int> NextReadAsync() => Reads.ReadAsync().AsTask().WaitAsync(WaitTimeout);
   internal Task<int> NextTeventAsync() => Tevents.ReadAsync().AsTask().WaitAsync(WaitTimeout);
   internal Task PublishAsync(int number)
   {
      State = number;
      return Sending.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new CountedPublication { Number = number });
   }

   internal async Task ReadAsync(IScopeResolver scope, CancellationToken stopping)
   {
      (Transaction.Current == null).Must().BeTrue();
      var result = await scope.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TheAnswerTuery(), stopping);
      _reads.Writer.TryWrite(result.Value);
      if(DuringRead != null) await DuringRead(result.Value, stopping);
   }

   public async ValueTask DisposeAsync()
   {
      await Receiving.DisposeAsync();
      await Sending.DisposeAsync();
      PublisherDiscovery.Dispose();
      SubscriberDiscovery.Dispose();
   }

   sealed class Publisher(BaselineTopology topology, bool queueWhileDown) : BestEffortEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      readonly BaselineTopology _topology = topology;
      readonly bool _queueWhileDown = queueWhileDown;
      public static string Name => nameof(Publisher);
      public static EndpointId Id { get; } = new(Guid.Parse("77c190e4-7946-4919-b189-cdd9c0c6d502"));
      protected override IReadOnlyList<EndpointId> PeersNotQueuedFor => _queueWhileDown ? [] : [Subscriber.Id];
      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireTessagingSpecificationTypeMappings();
         if(_topology._publisherClock is {} clock) registrar.Register(Singleton.For<TimeProvider>().Instance(clock));
      }

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery((TheAnswerTuery _) =>
         {
            if(Interlocked.Exchange(ref _topology._failNextBaselineTuery, 0) == 1)
            {
               _topology.FailedBaselineTuery.TrySetResult();
               throw new InvalidOperationException("The publisher could not read the baseline.");
            }
            return new NumberResource { Value = _topology.State };
         });
   }

   sealed class Subscriber(BaselineTopology topology) : BestEffortEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      readonly BaselineTopology _topology = topology;
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
      public static string Name => nameof(Subscriber);
      public static EndpointId Id { get; } = new(Guid.Parse("ce10717c-e6e2-41da-9a7e-2b2b13df7d4d"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((ICountTevent.Published it) =>
         {
            _topology._tevents.Writer.TryWrite(it.Number);
         });
      protected override void Declare(BestEffortEndpointBuilder endpoint)
      {
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(Publisher.Id, _topology.ReadAsync);
         if(!_topology._registerOtherCallbacks) return;
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(Publisher.Id, async (scope, stopping) =>
         {
            var result = await scope.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TheAnswerTuery(), stopping);
            _topology.OtherRegistration.TrySetResult(result.Value);
         });
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(new EndpointId(Guid.NewGuid()), (_, _) =>
         {
            _topology._unrelatedRegistration.TrySetResult();
            return Task.CompletedTask;
         });
      }
   }
}
