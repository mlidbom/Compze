using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Matrix;
using Compze.UnitOfWork;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>Two exactly-once endpoints in a host of their own, with databases of their own: a Sender, with no handlers, and a<br/>
/// Receiver, which partitions its handling order by the key of the <see cref="IKeyedThroughputTevent.Published"/>s the Sender<br/>
/// publishes, and handles them. Its handler waits for as long as each tevent says, and counts the tevents that reach it before<br/>
/// the one of their key published before them. The endpoints' databases commit as production's do when the test's timings<br/>
/// are asserted: <see cref="PerformanceTestDatabases.CommitDurability"/>.</summary>
class KeyedSenderAndReceiver : IAsyncDisposable
{
   ///<summary>How many units of work publish at the same time, at most: each key's tevents are published by one of them.</summary>
   const int PublishersAtOnce = 10;

   readonly TestingEndpointHost _host;
   readonly IIndependentTeventPublisher _sendersTeventPublisher;
   readonly ConcurrentDictionary<Guid, int> _lastHandledNumberOfEachKey = new();
   int _handled;
   int _handledOutOfTheirKeysOrder;
   TaskCompletionSource _allHandled = new();
   int _handledWhenAllAre;

   internal KeyedSenderAndReceiver()
   {
      _host = CurrentTestsEndpointHost.Create(durability: PerformanceTestDatabases.CommitDurability);
      var sender = _host.RegisterEndpoint(new SenderDeclaration());
      _host.RegisterEndpoint(new ReceiverDeclaration(this));
      _sendersTeventPublisher = sender.ServiceLocator.Resolve<IIndependentTeventPublisher>();
   }

   ///<summary>How many tevents the Receiver's handler got before the tevent of the same key published before them.</summary>
   internal int HandledOutOfTheirKeysOrder => Volatile.Read(ref _handledOutOfTheirKeysOrder);

   ///<summary>Starts the Sender and the Receiver, and completes once they have met.</summary>
   internal async Task StartAsync()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>Has the Sender publish <paramref name="tevents"/> tevents, spread evenly over <paramref name="keys"/> keys, each in a<br/>
   /// unit of work of its own, <see cref="PublishersAtOnce"/> at a time, whose handler waits for <paramref name="handlerWork"/>; and<br/>
   /// completes once the Receiver has handled them all.</summary>
   internal async Task PublishAndAwaitTheirHandlingAsync(int tevents, int keys, TimeSpan handlerWork)
   {
      var teventsOfEachKey = Math.Max(1, tevents / keys);
      var keysOfEachPublisher = 1.Through(keys).Select(_ => Guid.NewGuid()).Chunk(Math.Max(1, (int)Math.Ceiling((double)keys / PublishersAtOnce))).ToArray();
      _allHandled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      Volatile.Write(ref _handledWhenAllAre, Volatile.Read(ref _handled) + teventsOfEachKey * keys);

      await Task.WhenAll(keysOfEachPublisher.Select(PublishTheTeventsOfItsKeysAsync));
      await _allHandled.Task.WaitAsync(TimeSpan.FromSeconds(60));
      return;

      async Task PublishTheTeventsOfItsKeysAsync(Guid[] itsKeys)
      {
         for(var number = 1; number <= teventsOfEachKey; number++)
            foreach(var key in itsKeys)
               await _sendersTeventPublisher.PublishAsync(new KeyedThroughputTevent(key, number, (int)handlerWork.TotalMilliseconds));
      }
   }

   async Task HandleAsync(IKeyedThroughputTevent tevent, CancellationToken cancellationToken)
   {
      if(tevent.HandlerWorkMilliseconds > 0) await Task.Delay(tevent.HandlerWorkMilliseconds, cancellationToken);
      var last = _lastHandledNumberOfEachKey.GetValueOrDefault(tevent.Key);
      if(tevent.NumberWithinItsKey != last + 1) Interlocked.Increment(ref _handledOutOfTheirKeysOrder);
      _lastHandledNumberOfEachKey[tevent.Key] = Math.Max(last, tevent.NumberWithinItsKey);

      if(Interlocked.Increment(ref _handled) == Volatile.Read(ref _handledWhenAllAre)) _allHandled.TrySetResult();
   }

   public async ValueTask DisposeAsync() => await _host.DisposeAsync();

   class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedSender";
      public static EndpointId Id => new(Guid.Parse("5E0E9C56-9D0B-4D0E-8A39-0B5E1A2A7C11"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceTestTypeMappings();
   }

   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedReceiver";
      public static EndpointId Id => new(Guid.Parse("C2B0A3F4-6E1D-4B7A-9F58-3D4C5E6F7A22"));

      readonly KeyedSenderAndReceiver _pair;
      internal ReceiverDeclaration(KeyedSenderAndReceiver pair) => _pair = pair;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceTestTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.PartitionTheHandlingOrderBy(tessage => tessage is IKeyedThroughputTevent keyed ? keyed.Key : null);

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IKeyedThroughputTevent.Published tevent, IUnitOfWorkResolver _, CancellationToken cancellationToken) => _pair.HandleAsync(tevent, cancellationToken));
   }
}
