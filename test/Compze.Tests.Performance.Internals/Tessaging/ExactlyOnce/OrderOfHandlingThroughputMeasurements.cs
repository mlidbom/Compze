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
//wip: Measures the prototype of the design study src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md, which holds
//   what it measured. Not for main as it is: once the design is built, what must not slow down becomes performance tests.
public class OrderOfHandlingThroughputMeasurements : UniversalTestBase
{
   ///<summary>The most tessages an inbox handles at once.</summary>
   const int MostHandlingsAtOnce = 20;

   KeyedSenderAndReceiver? _pair;

   [PCT] public Task Handler_waiting_0_ms__AsAdmitted() => MeasureAsync(OrderOfHandling.AsAdmitted, keys: 100, handlerWorkMilliseconds: 0);
   [PCT] public Task Handler_waiting_0_ms__with_a_partitioner_that_declines() => MeasureAsync(OrderOfHandling.PartitionerThatDeclines, keys: 100, handlerWorkMilliseconds: 0);
   [PCT] public Task Handler_waiting_0_ms__None() => MeasureAsync(OrderOfHandling.None, keys: 100, handlerWorkMilliseconds: 0);
   [PCT] public Task Handler_waiting_0_ms__PerKey_with_100_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 100, handlerWorkMilliseconds: 0);

   [PCT] public Task Handler_waiting_5_ms__AsAdmitted() => MeasureAsync(OrderOfHandling.AsAdmitted, keys: 100, handlerWorkMilliseconds: 5);
   [PCT] public Task Handler_waiting_5_ms__PerKey_with_100_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 100, handlerWorkMilliseconds: 5);

   [PCT] public Task Handler_waiting_20_ms__AsAdmitted() => MeasureAsync(OrderOfHandling.AsAdmitted, keys: 100, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__None() => MeasureAsync(OrderOfHandling.None, keys: 100, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_1_key() => MeasureAsync(OrderOfHandling.PerKey, keys: 1, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_4_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 4, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_20_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 20, handlerWorkMilliseconds: 20);
   [PCT] public Task Handler_waiting_20_ms__PerKey_with_100_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 100, handlerWorkMilliseconds: 20);

   [PCT] public Task Handler_waiting_100_ms__None() => MeasureAsync(OrderOfHandling.None, keys: 100, handlerWorkMilliseconds: 100);
   [PCT] public Task Handler_waiting_100_ms__PerKey_with_100_keys() => MeasureAsync(OrderOfHandling.PerKey, keys: 100, handlerWorkMilliseconds: 100);

   async Task MeasureAsync(OrderOfHandling order, int keys, int handlerWorkMilliseconds)
   {
      var handlerWork = TimeSpan.FromMilliseconds(handlerWorkMilliseconds);
      _pair = new KeyedSenderAndReceiver(order);
      await _pair.StartAsync();

      await _pair.PublishAndAwaitTheirHandlingAsync(tevents: keys, keys, TimeSpan.Zero); //Warmup

      var round = await _pair.PublishAndAwaitTheirHandlingAsync(TeventsForARoundOfAFewSeconds(), keys, handlerWork);

      TestContext.Current.TestOutputHelper!.WriteLine(
         $"MEASURED|{TestEnv.SqlLayer}|{order}|keys {round.Keys}|handler asked to wait {handlerWorkMilliseconds} ms|handler took {round.MeanHandlerTime.TotalMilliseconds:F1} ms|{round.Tevents} tevents"
       + $"|published in {round.Published.TotalMilliseconds:F0} ms|handled in {round.Handled.TotalMilliseconds:F0} ms|published a second {round.Tevents / round.Published.TotalSeconds:F0}|handled a second {round.Tevents / round.Handled.TotalSeconds:F0}"
       + $"|most handled at once {round.MostHandledAtOnce}|handled out of their key's order {round.HandledOutOfTheirKeysOrder}");

      if(order != OrderOfHandling.None) round.HandledOutOfTheirKeysOrder.Must().Be(0);
      round.MostHandledAtOnce.Must().BeLessThanOrEqualTo(MostHandlingsAtOnceIn(order, keys));
      return;

      //Sized from roughly what the round is expected to get through a second, so that it takes two to three seconds.
      int TeventsForARoundOfAFewSeconds()
      {
         var aPairDeliversASecond = TestEnv.SqlLayer.ValueFor(mySql: 40, pgSql: 700, msSql: 600);
         var handledASecond = handlerWorkMilliseconds == 0
                                 ? aPairDeliversASecond
                                 : Math.Min(aPairDeliversASecond, MostHandlingsAtOnceIn(order, keys) * 1000 / (handlerWorkMilliseconds + 12));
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
