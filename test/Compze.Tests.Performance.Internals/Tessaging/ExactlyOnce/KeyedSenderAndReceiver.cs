using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>Three exactly-once endpoints in a host of their own, with databases of their own: a Sender, with no handlers; a<br/>
/// Receiver, which handles the <see cref="IKeyedThroughputTevent.Published"/>s the Sender publishes, in the order of handling it<br/>
/// was built with; and an endpoint downstream of the Receiver, which handles what the Receiver's handler publishes when a tevent<br/>
/// tells it to. The Receiver's handler waits for as long as each tevent says, and notes whether the tevents of each key reach it<br/>
/// in the order they were published, and how many of its handlings run at the same time.</summary>
//wip: Measures order per key for its build, src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md: removed once its
//   figures are recorded there, and what must not slow down is a performance test.
class KeyedSenderAndReceiver : IAsyncDisposable
{
   ///<summary>How many units of work publish at the same time, at most: each key's tevents are published by one of them.</summary>
   const int PublishersAtOnce = 10;

   readonly TestingEndpointHost _host;
   readonly IIndependentTeventPublisher _sendersTeventPublisher;
   readonly ConcurrentDictionary<Guid, int> _lastHandledNumberOfEachKey = new();
   int _handled;
   int _handledDownstream;
   int _handledOutOfTheirKeysOrder;
   int _handlingNow;
   int _handlingNowOfThoseThePartitionerDeclines;
   int _handledBesideOneThePartitionerDeclined;
   int _mostHandledAtOnce;
   long _handlerTicks;
   TaskCompletionSource _allHandled = new();
   int _handledWhenAllAre;

   ///<param name="order">The order the Receiver handles the tevents in.</param>
   internal KeyedSenderAndReceiver(OrderOfHandling order)
   {
      _host = CurrentTestsEndpointHost.Create();
      var sender = _host.RegisterEndpoint(new SenderDeclaration());
      _host.RegisterEndpoint(new ReceiverDeclaration(this, order));
      _host.RegisterEndpoint(new DownstreamDeclaration(this));
      _sendersTeventPublisher = sender.ServiceLocator.Resolve<IIndependentTeventPublisher>();
   }

   internal async Task StartAsync()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
   }

   ///<summary>Has the Sender publish <paramref name="tevents"/> tevents, spread evenly over <paramref name="keys"/> keys, whose<br/>
   /// handler waits for <paramref name="handlerWork"/>, and completes once the Receiver has handled them all. Of the tevents each<br/>
   /// unit of work publishes, one in <paramref name="oneInThisManyIsDeclinedByThePartitioner"/> is one the Receiver's ordering<br/>
   /// partitioner declines: none when that is 0.</summary>
   internal async Task<Round> PublishAndAwaitTheirHandlingAsync(int tevents, int keys, TimeSpan handlerWork, int oneInThisManyIsDeclinedByThePartitioner = 0, HandlerPublishes handlerPublishes = HandlerPublishes.Nothing)
   {
      var teventsOfEachKey = Math.Max(1, tevents / keys);
      var keysOfEachPublisher = 1.Through(keys).Select(_ => Guid.NewGuid()).Chunk(Math.Max(1, (int)Math.Ceiling((double)keys / PublishersAtOnce))).ToArray();
      var total = teventsOfEachKey * keys;

      _handledOutOfTheirKeysOrder = 0;
      _handledBesideOneThePartitionerDeclined = 0;
      _mostHandledAtOnce = 0;
      _handlerTicks = 0;
      _allHandled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      Volatile.Write(ref _handledWhenAllAre, Volatile.Read(ref _handled) + total);

      var started = Stopwatch.GetTimestamp();
      await Task.WhenAll(keysOfEachPublisher.Select(PublishTheTeventsOfItsKeysAsync));
      var published = Stopwatch.GetElapsedTime(started);
      await _allHandled.Task.WaitAsync(TimeSpan.FromSeconds(60));
      var handled = Stopwatch.GetElapsedTime(started);
      if(handlerPublishes != HandlerPublishes.Nothing) await AwaitHandledDownstreamAsync(total);

      return new Round(total, keys, handlerWork, published, handled, _mostHandledAtOnce, _handledOutOfTheirKeysOrder, _handledBesideOneThePartitionerDeclined,
                       meanHandlerTime: Stopwatch.GetElapsedTime(0, Volatile.Read(ref _handlerTicks) / total));

      async Task PublishTheTeventsOfItsKeysAsync(Guid[] itsKeys)
      {
         var published = 0;
         for(var number = 1; number <= teventsOfEachKey; number++)
            foreach(var key in itsKeys)
               await _sendersTeventPublisher.PublishAsync(new KeyedThroughputTevent(key, number, (int)handlerWork.TotalMilliseconds,
                                                                                    isDeclinedByThePartitioner: oneInThisManyIsDeclinedByThePartitioner != 0 && ++published % oneInThisManyIsDeclinedByThePartitioner == 0,
                                                                                    handlerPublishes));
      }

      //Outside what the round times: only so that the next round, and the host's disposal, find nothing under way.
      async Task AwaitHandledDownstreamAsync(int count)
      {
         var deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60;
         while(Volatile.Read(ref _handledDownstream) < count)
         {
            if(Stopwatch.GetTimestamp() > deadline) throw new TimeoutException($"The endpoint downstream handled {_handledDownstream} of {count} tevents within a minute.");
            await Task.Delay(10);
         }
         Volatile.Write(ref _handledDownstream, 0);
      }
   }

   async Task HandleAsync(IKeyedThroughputTevent tevent, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken)
   {
      var began = Stopwatch.GetTimestamp();
      var handlingNow = Interlocked.Increment(ref _handlingNow);
      InterlockedMax(ref _mostHandledAtOnce, handlingNow);
      //One the partitioner declines is handled alone: no other is handled while it is.
      if(tevent.IsDeclinedByThePartitioner)
      {
         Interlocked.Increment(ref _handlingNowOfThoseThePartitionerDeclines);
         if(handlingNow != 1) Interlocked.Increment(ref _handledBesideOneThePartitionerDeclined);
      } else if(Volatile.Read(ref _handlingNowOfThoseThePartitionerDeclines) != 0) Interlocked.Increment(ref _handledBesideOneThePartitionerDeclined);

      try
      {
         if(tevent.HandlerPublishes == HandlerPublishes.BeforeItWaits) await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new DownstreamThroughputTevent(), cancellationToken);
         if(tevent.HandlerWorkMilliseconds > 0) await Task.Delay(tevent.HandlerWorkMilliseconds, cancellationToken);
         if(tevent.HandlerPublishes == HandlerPublishes.AfterItHasWaited) await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new DownstreamThroughputTevent(), cancellationToken);
         var last = _lastHandledNumberOfEachKey.GetValueOrDefault(tevent.Key);
         if(tevent.NumberWithinItsKey != last + 1) Interlocked.Increment(ref _handledOutOfTheirKeysOrder);
         _lastHandledNumberOfEachKey[tevent.Key] = Math.Max(last, tevent.NumberWithinItsKey);
      }
      finally
      {
         if(tevent.IsDeclinedByThePartitioner) Interlocked.Decrement(ref _handlingNowOfThoseThePartitionerDeclines);
         Interlocked.Decrement(ref _handlingNow);
         Interlocked.Add(ref _handlerTicks, Stopwatch.GetTimestamp() - began);
      }

      if(Interlocked.Increment(ref _handled) == Volatile.Read(ref _handledWhenAllAre)) _allHandled.TrySetResult();
   }

   static void InterlockedMax(ref int target, int value)
   {
      int current;
      do current = Volatile.Read(ref target);
      while(value > current && Interlocked.CompareExchange(ref target, value, current) != current);
   }

   public async ValueTask DisposeAsync() => await _host.DisposeAsync();

   ///<summary>The order a Receiver handles the tevents in.</summary>
   internal enum OrderOfHandling
   {
      ///<summary><see cref="HandlingOrder.AsAdmitted"/>, with no ordering partitioner: one at a time for the whole endpoint.</summary>
      AsAdmitted,

      ///<summary><see cref="HandlingOrder.None"/>: up to 20 at once, in no order.</summary>
      None,

      ///<summary><see cref="HandlingOrder.AsAdmitted"/>, with an ordering partitioner that names each tevent's key: the tevents<br/>
      /// of one key one at a time, in order, and different keys at the same time.</summary>
      PerKey,

      ///<summary><see cref="HandlingOrder.AsAdmitted"/>, with an ordering partitioner that declines every tevent: one at a time<br/>
      /// for the whole endpoint, as <see cref="AsAdmitted"/>, but with what asking the partitioner costs.</summary>
      PartitionerThatDeclines
   }

   ///<summary>What one round of publishing and handling measured.</summary>
   internal class Round(int tevents, int keys, TimeSpan handlerWork, TimeSpan published, TimeSpan handled, int mostHandledAtOnce, int handledOutOfTheirKeysOrder, int handledBesideOneThePartitionerDeclined, TimeSpan meanHandlerTime)
   {
      internal int Tevents { get; } = tevents;
      internal int Keys { get; } = keys;
      internal TimeSpan HandlerWork { get; } = handlerWork;

      ///<summary>From the first publish until the last publish had returned.</summary>
      internal TimeSpan Published { get; } = published;

      ///<summary>From the first publish until the Receiver had handled the last tevent.</summary>
      internal TimeSpan Handled { get; } = handled;

      internal int MostHandledAtOnce { get; } = mostHandledAtOnce;

      ///<summary>How many tevents the handler got before the tevent of the same key published before it.</summary>
      internal int HandledOutOfTheirKeysOrder { get; } = handledOutOfTheirKeysOrder;

      ///<summary>How many times a tevent was handled at the same time as one the Receiver's ordering partitioner declined.</summary>
      internal int HandledBesideOneThePartitionerDeclined { get; } = handledBesideOneThePartitionerDeclined;

      ///<summary>How long the handler took on average, its wait included.</summary>
      internal TimeSpan MeanHandlerTime { get; } = meanHandlerTime;
   }

   class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedSender";
      public static EndpointId Id => new(Guid.Parse("5E0E9C56-9D0B-4D0E-8A39-0B5E1A2A7C11"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceTestTypeMappings();
   }

   class DownstreamDeclaration : ExactlyOnceEndpointDeclaration<DownstreamDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedDownstream";
      public static EndpointId Id => new(Guid.Parse("7D3F1B86-2A4C-4E5D-B6F7-8091A2B3C433"));

      readonly KeyedSenderAndReceiver _pair;
      internal DownstreamDeclaration(KeyedSenderAndReceiver pair) => _pair = pair;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceTestTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IDownstreamThroughputTevent.Published _, IUnitOfWorkResolver _) => { Interlocked.Increment(ref _pair._handledDownstream); }, HandlingOrder.None);
   }

   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "KeyedReceiver";
      public static EndpointId Id => new(Guid.Parse("C2B0A3F4-6E1D-4B7A-9F58-3D4C5E6F7A22"));

      readonly KeyedSenderAndReceiver _pair;
      readonly OrderOfHandling _order;

      internal ReceiverDeclaration(KeyedSenderAndReceiver pair, OrderOfHandling order)
      {
         _pair = pair;
         _order = order;
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceTestTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IKeyedThroughputTevent.Published tevent, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken) => _pair.HandleAsync(tevent, unitOfWork, cancellationToken),
                    _order == OrderOfHandling.None ? HandlingOrder.None : HandlingOrder.AsAdmitted);

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         switch(_order)
         {
            case OrderOfHandling.PerKey:
               endpoint.PartitionTheHandlingOrderBy(tessage => tessage is IKeyedThroughputTevent { IsDeclinedByThePartitioner: false } keyed ? keyed.Key : null);
               break;
            case OrderOfHandling.PartitionerThatDeclines:
               endpoint.PartitionTheHandlingOrderBy(_ => null);
               break;
         }
      }
   }
}
