using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.Matrix;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.BestEffort.Handover;

///<summary>A subscriber, and any number of instances of one publisher endpoint: each instance a publisher endpoint of its own,<br/>
/// under the publisher's one endpoint id, as when the publisher restarts or hands over to a new process. Each instance<br/>
/// discovers the subscriber through a registry of its own, so the instances never meet each other, and only meet the<br/>
/// subscriber when a specification has them, through a relay if it wants to.</summary>
///<remarks>What the subscriber does is recorded, in order, in <see cref="Happenings"/>: <c>"start notice"</c> when its start-notice<br/>
/// handler for the publisher runs, and <c>"N began"</c> and <c>"N handled"</c> around its handling of the tevent numbered N.</remarks>
sealed class HandoverTopology : IAsyncDisposable
{
   internal const string StartNotice = "start notice";
   internal static string Began(int number) => $"{number} began";
   internal static string Handled(int number) => $"{number} handled";
   internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly ConcurrentDictionary<int, TaskCompletionSource> _heldHandlings = [];
   readonly List<PublisherInstance> _publisherInstances = [];
   internal Happenings Happenings { get; } = new(Patience);
   internal BestEffortEndpoint Subscriber { get; }

   HandoverTopology(TimeProvider? subscriberClock)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      if(subscriberClock != null) builder.Registrar.Register(Singleton.For<TimeProvider>().Instance(subscriberClock));
      Subscriber = new SubscriberDeclaration(this).Build(builder, new DiscoveryEnvironment());
   }

   internal static async Task<HandoverTopology> StartAsync(TimeProvider? subscriberClock = null)
   {
      var topology = new HandoverTopology(subscriberClock);
      await topology.Subscriber.StartAsync();
      return topology;
   }

   ///<summary>A new instance of the publisher, started, which has not met the subscriber yet. It is newer than every instance<br/>
   /// started before it, as a peer orders them: created in a later millisecond.</summary>
   ///<remarks>A peer orders two instances by the millisecond each was created in, and two created in one millisecond by the<br/>
   /// rest of their ids, which are random (Compze.Tessaging's <c>EndpointInstance.StartedAfter</c>). Two instances started one<br/>
   /// after the other can be created in one millisecond, and the later one would then be the older one half the time.</remarks>
   internal async Task<PublisherInstance> StartPublisherInstanceAsync()
   {
      await UntilTheMillisecondTheLastInstanceWasCreatedInHasPassedAsync();
      var instance = new PublisherInstance(this);
      _publisherInstances.Add(instance);
      await instance.Endpoint.StartAsync();
      _theLastInstanceWasCreatedNoLaterThan = DateTimeOffset.UtcNow;
      return instance;
   }

   DateTimeOffset _theLastInstanceWasCreatedNoLaterThan = DateTimeOffset.MinValue;

   async Task UntilTheMillisecondTheLastInstanceWasCreatedInHasPassedAsync()
   {
      while(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() <= _theLastInstanceWasCreatedNoLaterThan.ToUnixTimeMilliseconds())
         await Task.Delay(TimeSpan.FromMilliseconds(1));
   }

   ///<summary>Has the subscriber's handler of the tevent numbered <paramref name="number"/> wait, once it began, until<br/>
   /// <see cref="ReleaseTheHandlingOf"/>.</summary>
   internal void HoldTheHandlingOf(int number) => _heldHandlings[number] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
   internal void ReleaseTheHandlingOf(int number) => _heldHandlings[number].SetResult();

   public async ValueTask DisposeAsync()
   {
      foreach(var held in _heldHandlings.Values) held.TrySetResult();
      await Subscriber.DisposeAsync();
      foreach(var instance in _publisherInstances) await instance.DisposeAsync();
   }

   ///<summary>One instance of the publisher.</summary>
   internal sealed class PublisherInstance : IAsyncDisposable
   {
      readonly HandoverTopology _topology;
      readonly ControlledEndpointDiscovery _discovery = new();
      bool _disposed;
      internal BestEffortEndpoint Endpoint { get; }

      internal PublisherInstance(HandoverTopology topology)
      {
         _topology = topology;
         Endpoint = new PublisherDeclaration().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment(_discovery));
      }

      ///<summary>Has this instance discover the subscriber, at <paramref name="via"/> when given, such as a relay's address, and<br/>
      /// waits until it has installed its route to the subscriber.</summary>
      internal Task MeetTheSubscriberAsync(EndpointAddress? via = null) =>
         _discovery.DiscoverAsync(Endpoint, new ControlledEndpointDiscovery.Peer(_topology.Subscriber, typeof(AddTuery), via));

      internal Task PublishAsync(int number) => Endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new CountedPublication { Number = number });

      public async ValueTask DisposeAsync()
      {
         if(_disposed) return;
         _disposed = true;
         await Endpoint.DisposeAsync();
         _discovery.Dispose();
      }
   }

   sealed class PublisherDeclaration : BestEffortEndpointDeclaration<PublisherDeclaration>, IEndpointIdentity
   {
      public static string Name => "HandingOverPublisher";
      public static EndpointId Id { get; } = new(Guid.Parse("4f0e8a51-9d3c-4b7e-a2f6-1c85d9e07b34"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   sealed class SubscriberDeclaration(HandoverTopology topology) : BestEffortEndpointDeclaration<SubscriberDeclaration>, IEndpointIdentity
   {
      readonly HandoverTopology _topology = topology;
      public static string Name => "SubscriberOfTheHandingOverPublisher";
      public static EndpointId Id { get; } = new(Guid.Parse("a7d2c6e9-3b18-4f05-8e4a-0c9b17f52d68"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent(async (ICountTevent.Published it, IUnitOfWorkResolver _) =>
         {
            _topology.Happenings.Add(Began(it.Number));
            if(_topology._heldHandlings.TryGetValue(it.Number, out var held)) await held.Task.WaitAsync(Patience);
            _topology.Happenings.Add(Handled(it.Number));
         });

      protected override void Declare(BestEffortEndpointBuilder endpoint) =>
         endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(PublisherDeclaration.Id, (_, _) =>
         {
            _topology.Happenings.Add(StartNotice);
            return Task.CompletedTask;
         });
   }
}
