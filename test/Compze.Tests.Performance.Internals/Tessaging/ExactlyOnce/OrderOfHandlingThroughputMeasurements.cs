using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce.KeyedSenderAndReceiver;

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>Measures how many exactly-once tevents a Sender gets through to a Receiver's handler a second, by the order the<br/>
/// Receiver handles them in and by how long its handler waits: each fact is one round, sized to take a few seconds, and writes<br/>
/// what it measured as one line of the test's output. It limits nothing: it holds only that the tevents of each key were handled<br/>
/// in the order they were published, where the order of handling promises that.</summary>
//wip: Measures order per key for its build, src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md, which holds what
//   it measured: removed once the figures are recorded there, and what must not slow down is a performance test.
public class OrderOfHandlingThroughputMeasurements : UniversalTestBase
{
   ///<summary>The most tessages an inbox handles at once.</summary>
   const int MostHandlingsAtOnce = 20;

   KeyedSenderAndReceiver? _pair;

   ///<summary>More keys than the inbox handles tessages at once, and few enough for each to get several tevents in a round.</summary>
   const int ManyKeys = 100;

   [PCT] public Task Handler_waiting_0_ms__AsAdmitted() => MeasureAsync(OrderOfHandling.AsAdmitted, ManyKeys, handlerWorkMilliseconds: 0);
   [PCT] public Task Handler_waiting_0_ms__with_a_partitioner_that_declines() => MeasureAsync(OrderOfHandling.PartitionerThatDeclines, ManyKeys, handlerWorkMilliseconds: 0);
   [PCT] public Task Handler_waiting_0_ms__None() => MeasureAsync(OrderOfHandling.None, ManyKeys, handlerWorkMilliseconds: 0);
   [PCT] public Task Handler_waiting_0_ms__PerKey_with_many_keys() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 0);

   [PCT] public Task Handler_waiting_5_ms__AsAdmitted() => MeasureAsync(OrderOfHandling.AsAdmitted, ManyKeys, handlerWorkMilliseconds: 5);
   [PCT] public Task Handler_waiting_5_ms__PerKey_with_many_keys() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 5);

   [PCT] public Task Handler_waiting_20_ms__AsAdmitted() => MeasureAsync(OrderOfHandling.AsAdmitted, ManyKeys, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__None() => MeasureAsync(OrderOfHandling.None, ManyKeys, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_1_key() => MeasureAsync(OrderOfHandling.PerKey, keys: 1, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_4_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 4, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_20_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 20, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_many_keys() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_many_keys_and_1_in_100_declined() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 20, oneInThisManyIsDeclinedByThePartitioner: 100);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_many_keys_and_1_in_10_declined() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 20, oneInThisManyIsDeclinedByThePartitioner: 10);

   [PCT] public Task Handler_waiting_20_ms__PerKey_with_many_keys__publishing_before_it_waits() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 20, handlerPublishes: HandlerPublishes.BeforeItWaits);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_many_keys__publishing_after_it_has_waited() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 20, handlerPublishes: HandlerPublishes.AfterItHasWaited);
   [PCT] public Task Handler_waiting_20_ms__AsAdmitted__publishing_before_it_waits() => MeasureAsync(OrderOfHandling.AsAdmitted, ManyKeys, handlerWorkMilliseconds: 20, handlerPublishes: HandlerPublishes.BeforeItWaits);
   [PCT] public Task Handler_waiting_20_ms__None__publishing_before_it_waits() => MeasureAsync(OrderOfHandling.None, ManyKeys, handlerWorkMilliseconds: 20, handlerPublishes: HandlerPublishes.BeforeItWaits);
   [PCT] public Task Handler_waiting_20_ms__None__publishing_after_it_has_waited() => MeasureAsync(OrderOfHandling.None, ManyKeys, handlerWorkMilliseconds: 20, handlerPublishes: HandlerPublishes.AfterItHasWaited);

   [PCT] public Task Handler_waiting_100_ms__None() => MeasureAsync(OrderOfHandling.None, ManyKeys, handlerWorkMilliseconds: 100);
   [PCT] public Task Handler_waiting_100_ms__PerKey_with_many_keys() => MeasureAsync(OrderOfHandling.PerKey, ManyKeys, handlerWorkMilliseconds: 100);

   async Task MeasureAsync(OrderOfHandling order, int keys, int handlerWorkMilliseconds, int oneInThisManyIsDeclinedByThePartitioner = 0, HandlerPublishes handlerPublishes = HandlerPublishes.Nothing)
   {
      var handlerWork = TimeSpan.FromMilliseconds(handlerWorkMilliseconds);
      _pair = new KeyedSenderAndReceiver(order);
      await _pair.StartAsync();

      await _pair.PublishAndAwaitTheirHandlingAsync(tevents: keys, keys, TimeSpan.Zero); //Warmup

      var round = await _pair.PublishAndAwaitTheirHandlingAsync(TeventsForARoundOfAFewSeconds(), keys, handlerWork, oneInThisManyIsDeclinedByThePartitioner, handlerPublishes);

      TestContext.Current.TestOutputHelper!.WriteLine(
         $"MEASURED|{TestEnv.SqlLayer}|{order}|keys {round.Keys}|declined 1 in {oneInThisManyIsDeclinedByThePartitioner}|handler publishes {handlerPublishes}|handler asked to wait {handlerWorkMilliseconds} ms|handler took {round.MeanHandlerTime.TotalMilliseconds:F1} ms|{round.Tevents} tevents"
       + $"|published in {round.Published.TotalMilliseconds:F0} ms|handled in {round.Handled.TotalMilliseconds:F0} ms|published a second {round.Tevents / round.Published.TotalSeconds:F0}|handled a second {round.Tevents / round.Handled.TotalSeconds:F0}"
       + $"|most handled at once {round.MostHandledAtOnce}|handled out of their key's order {round.HandledOutOfTheirKeysOrder}|handled beside one the partitioner declined {round.HandledBesideOneThePartitionerDeclined}");

      if(order != OrderOfHandling.None) round.HandledOutOfTheirKeysOrder.Must().Be(0);
      if(order == OrderOfHandling.PerKey) round.HandledBesideOneThePartitionerDeclined.Must().Be(0);
      round.MostHandledAtOnce.Must().BeLessThanOrEqualTo(MostHandlingsAtOnceIn(order, keys));
      return;

      //Sized from roughly what the round is expected to get through a second, so that it takes two to three seconds.
      int TeventsForARoundOfAFewSeconds()
      {
         //Since delivery in batches and one statement for each batch (Compze.Tessaging 0.56.0 and 0.59.1), a pair delivers about
         //2,000 a second on threadripper; sized lower, so that a round takes no less than a few seconds here.
         var aPairDeliversASecond = TestEnv.SqlLayer.ValueFor(mySql: 1500, pgSql: 1500, msSql: 1500);
         var handledASecond = handlerWorkMilliseconds == 0
                                 ? aPairDeliversASecond
                                 : Math.Min(aPairDeliversASecond, MostHandlingsAtOnceIn(order, keys) * 1000 / (handlerWorkMilliseconds + 2));
         if(oneInThisManyIsDeclinedByThePartitioner != 0) handledASecond = Math.Min(handledASecond, 20 * oneInThisManyIsDeclinedByThePartitioner);
         if(handlerPublishes == HandlerPublishes.BeforeItWaits) handledASecond = Math.Min(handledASecond, 1000 / (handlerWorkMilliseconds + 2));
         return Math.Max(keys, (int)(handledASecond * 2.5));
      }
   }

   static int MostHandlingsAtOnceIn(OrderOfHandling order, int keys) => order switch
   {
      OrderOfHandling.AsAdmitted              => 1,
      OrderOfHandling.PartitionerThatDeclines => 1,
      OrderOfHandling.None                    => MostHandlingsAtOnce,
      OrderOfHandling.PerKey                  => Math.Min(keys, MostHandlingsAtOnce),
      _                                       => throw new ArgumentOutOfRangeException(nameof(order), order, null)
   };

   protected override async Task DisposeAsyncInternal()
   {
      if(_pair != null) await _pair.DisposeAsync();
   }
}
