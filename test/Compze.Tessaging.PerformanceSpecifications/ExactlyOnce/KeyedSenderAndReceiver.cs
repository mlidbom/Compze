using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Matrix;
using Compze.UnitOfWork;

namespace Compze.Tessaging.PerformanceSpecifications.ExactlyOnce;

///<summary>Two exactly-once endpoints in a host of their own, with databases of their own: a Sender, with no handlers, and a<br/>
/// Receiver, which partitions its handling order by the key of the <see cref="IKeyedThroughputTevent.Published"/>s the Sender<br/>
/// publishes, and handles them. Its handler waits for as long as each tevent says, and counts the tevents that reach it before<br/>
/// the one of their key published before them. The endpoints' databases commit as production's do when the test's timings<br/>
/// are asserted: <see cref="PerformanceTestDatabases.CommitDurability"/>.</summary>
class KeyedSenderAndReceiver : IAsyncDisposable
{
   ///<summary>How many units of work publish at the same time, at most: each key's tevents are published by one of them.</summary>
   const int MaxConcurrentPublishers = 10;

   readonly TestingEndpointHost _host;
   readonly IIndependentTeventPublisher _teventPublisher;
   readonly ConcurrentDictionary<Guid, int> _lastHandledNumberByKey = new();
   int _handled;
   int _outOfOrderTeventCount;
   TaskCompletionSource _allHandled = new();
   int _targetHandledCount;

   internal KeyedSenderAndReceiver()
   {
      _host = MatrixEndpointHost.Create(durability: PerformanceTestDatabases.CommitDurability);
      var sender = _host.RegisterEndpoint(new SenderDeclaration());
      _host.RegisterEndpoint(new ReceiverDeclaration(this));
      _teventPublisher = sender.ServiceLocator.Resolve<IIndependentTeventPublisher>();
   }

   ///<summary>How many tevents the Receiver's handler got before the tevent of the same key published before them.</summary>
   internal int OutOfOrderTeventCount => Volatile.Read(ref _outOfOrderTeventCount);

   ///<summary>Starts the Sender and the Receiver, and completes once they have discovered each other.</summary>
   internal async Task StartAsync()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>Has the Sender publish <paramref name="tevents"/> tevents, spread evenly over <paramref name="keys"/> keys, each in a<br/>
   /// unit of work of its own, <see cref="MaxConcurrentPublishers"/> at a time, whose handler waits for <paramref name="handlerWork"/>; and<br/>
   /// completes once the Receiver has handled them all.</summary>
   internal async Task PublishAndAwaitHandlingAsync(int tevents, int keys, TimeSpan handlerWork)
   {
      var teventsPerKey = Math.Max(1, tevents / keys);
      var keysByPublisher = 1.Through(keys).Select(_ => Guid.NewGuid()).Chunk(Math.Max(1, (int)Math.Ceiling((double)keys / MaxConcurrentPublishers))).ToArray();
      _allHandled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      Volatile.Write(ref _targetHandledCount, Volatile.Read(ref _handled) + teventsPerKey * keys);

      await Task.WhenAll(keysByPublisher.Select(PublishAssignedKeysAsync));
      await _allHandled.Task.WaitAsync(TimeSpan.FromSeconds(60));
      return;

      async Task PublishAssignedKeysAsync(Guid[] assignedKeys)
      {
         for(var number = 1; number <= teventsPerKey; number++)
            foreach(var key in assignedKeys)
               await _teventPublisher.PublishAsync(new KeyedThroughputTevent(key, number, (int)handlerWork.TotalMilliseconds));
      }
   }

   async Task HandleAsync(IKeyedThroughputTevent tevent, CancellationToken cancellationToken)
   {
      if(tevent.HandlerWorkMilliseconds > 0) await Task.Delay(tevent.HandlerWorkMilliseconds, cancellationToken);
      var last = _lastHandledNumberByKey.GetValueOrDefault(tevent.Key);
      if(tevent.NumberWithinItsKey != last + 1) Interlocked.Increment(ref _outOfOrderTeventCount);
      _lastHandledNumberByKey[tevent.Key] = Math.Max(last, tevent.NumberWithinItsKey);

      if(Interlocked.Increment(ref _handled) == Volatile.Read(ref _targetHandledCount)) _allHandled.TrySetResult();
   }

   public async ValueTask DisposeAsync() => await _host.DisposeAsync();

   class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedSender";
      public static EndpointId Id => new(Guid.Parse("5E0E9C56-9D0B-4D0E-8A39-0B5E1A2A7C11"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceSpecificationTypeMappings();
   }

   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedReceiver";
      public static EndpointId Id => new(Guid.Parse("C2B0A3F4-6E1D-4B7A-9F58-3D4C5E6F7A22"));

      readonly KeyedSenderAndReceiver _pair;
      internal ReceiverDeclaration(KeyedSenderAndReceiver pair) => _pair = pair;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceSpecificationTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.PartitionHandlingOrderBy(tessage => tessage is IKeyedThroughputTevent keyed ? keyed.Key : null);

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IKeyedThroughputTevent.Published tevent, IUnitOfWorkResolver _, CancellationToken cancellationToken) => _pair.HandleAsync(tevent, cancellationToken));
   }
}
