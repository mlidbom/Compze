using System.Diagnostics;
using System.Globalization;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Threading;
using Compze.Threading.Testing;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_with_an_index_by_question
{
   public partial class when_measuring
   {
      [PCT] public async Task what_a_commit_waits_for_a_read_of_one_vocab_and_sixteen_indexed_vocabs()
      {
         var report = Environment.GetEnvironmentVariable("TAGGREGATE_STORE_MEASUREMENT_FILE");
         if(report == null) return;

         InUnitOfWorkWithItsUpdater(updater =>
         {
            for(var index = 1; index < 16; index++) updater.Add(StoredVocab.Create(EntityId.New(), "taberu"));
         });
         var store = Container.RootResolver.Resolve<IMemoryImageStateStore>();
         var reader = Reader;
         var byQuestion = ByQuestion;
         var readDurations = new List<TimeSpan>();
         var firstRead = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
         using var stop = new CancellationTokenSource();

         Commit(100);
         for(var warmup = 0; warmup < 100; warmup++) store.ConsistentRead(ReadValues);
         var baseline = Commit(2_000);
         var reading = TaskCE.RunOnDedicatedThreadAsync(() =>
         {
            store.ConsistentRead(ReadValues);
            firstRead.AwaitPassThrough();
            while(!stop.IsCancellationRequested)
            {
               var start = Stopwatch.GetTimestamp();
               store.ConsistentRead(ReadValues);
               readDurations.Add(Stopwatch.GetElapsedTime(start));
            }
         });
         List<TimeSpan> withReader;
         try
         {
            await firstRead.AwaitPassedThroughCountEqualToAsync(1);
            withReader = Commit(2_000);
         } finally
         {
            await stop.CancelAsync();
            await reading;
         }
         await File.AppendAllLinesAsync(report, [Distribution("Whole unit of work, no reader", baseline),
                                                 Distribution("Whole unit of work, concurrent reader", withReader),
                                                 Distribution("One committed read, concurrent writer", readDurations)]);

         (string Question, string[] Meanings) ReadValues() =>
            (reader.Get<StoredVocab>(VocabId).Question, byQuestion.Lookup("taberu").Select(it => it.Current.Meaning).ToArray());

         List<TimeSpan> Commit(int count)
         {
            var durations = new List<TimeSpan>(count);
            for(var iteration = 0; iteration < count; iteration++)
            {
               var meaning = iteration.ToString(CultureInfo.InvariantCulture);
               var start = Stopwatch.GetTimestamp();
               InUnitOfWorkWithItsUpdater(updater => updater.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning(meaning));
               durations.Add(Stopwatch.GetElapsedTime(start));
            }
            return durations;
         }

         static string Distribution(string operation, List<TimeSpan> durations)
         {
            durations.Sort();
            return $"{operation}: {durations.Count} samples, median {durations[durations.Count / 2].TotalMicroseconds:F2} µs, p95 {durations[(int)(durations.Count * 0.95)].TotalMicroseconds:F2} µs.";
         }
      }
   }
}
