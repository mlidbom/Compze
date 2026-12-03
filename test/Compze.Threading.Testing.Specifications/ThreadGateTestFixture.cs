using Compze.Internals.SystemCE.LinqCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Threading.Testing.Specifications;

class ThreadGateTestFixture : IDisposable
{
   public readonly IThreadGate Gate;
   public int NumberOfThreads { get; private init; }
   IReadOnlyList<Entrant> _entrantTevents = [];
   Task[] _tasksPassingGate = [];

   class Entrant
   {
      public ManualResetEventSlim HasStarted { get; init; } = new();
      public ManualResetEventSlim HasCompleted { get; init; } = new();
   }

   public static ThreadGateTestFixture StartEntrantsOnThreads(int threadCount)
   {
      var fixture = new ThreadGateTestFixture
                    {
                       NumberOfThreads = threadCount
                    };
      fixture.StartThreads();
      return fixture;
   }

   ThreadGateTestFixture()
   {
      Gate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "FixtureGate");
      NumberOfThreads = 10;
   }

   void StartThreads()
   {
      _entrantTevents = 1.Through(NumberOfThreads)
                       .Select(_ => new Entrant())
                       .ToList();

      _tasksPassingGate = _entrantTevents.Select(
                                           entrantTevent => TaskCE.RunOnDedicatedThreadAsync(
                                              () =>
                                              {
                                                 entrantTevent.HasStarted.Set();
                                                 Gate.AwaitPassThrough();
                                                 entrantTevent.HasCompleted.Set();
                                              }))
                                       .ToArray();
   }

   public int ThreadsPassedTheGate(TimeSpan waitTime)
   {
      Thread.Sleep(waitTime);
      return _entrantTevents.Count(entrant => entrant.HasCompleted.IsSet);
   }

   public ThreadGateTestFixture WaitForAllThreadsToQueueUpAtPassThrough()
   {
      Gate.AwaitQueueLengthEqualTo(NumberOfThreads);
      return this;
   }

   public void Dispose()
   {
      Gate.Open();
#pragma warning disable VSTHRD002 // The gate is open, so the entrants finish: the fixture waits for them in its synchronous Dispose.
      Task.WaitAll(_tasksPassingGate);
#pragma warning restore VSTHRD002
   }
}
