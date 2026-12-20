using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The threads that some work of a memory image state store ran on since a specification started recording them, such as the restores of<br/>
/// a container's <see cref="ThreadRecordingVocab"/>s, which a singleton service of the container records, or an index's key function. Each<br/>
/// operation reports its thread. It can have each wait until one has run on another thread, so that a load that does the work on several threads<br/>
/// at once shows it, whatever the timing, and one that doesn't fails after a while.</summary>
sealed class RecordedThreads
{
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(30);

   readonly IAwaitableThreadShared<HashSet<int>> _threads = IAwaitableThreadShared.New(new HashSet<int>());
   bool _eachWaitsForOneOnAnotherThread;

   ///<summary>The threads that the work ran on since <see cref="BeginRecording"/>.</summary>
   internal IReadOnlyList<int> Threads => _threads.Read(it => it.Order().ToList());

   ///<summary>Forgets the threads recorded so far, such as those of a unit of work's copies, and records anew: with each piece of the work from<br/>
   /// now on waiting until one has run on another thread if <paramref name="eachWaitsForOneOnAnotherThread"/>.</summary>
   internal void BeginRecording(bool eachWaitsForOneOnAnotherThread)
   {
      _threads.Update(it => it.Clear());
      _eachWaitsForOneOnAnotherThread = eachWaitsForOneOnAnotherThread;
   }

   ///<summary>Records the thread a piece of the work runs on.</summary>
   internal void Record()
   {
      var thread = Environment.CurrentManagedThreadId;
      _threads.Update(it => it.Add(thread));
      if(_eachWaitsForOneOnAnotherThread) _threads.Await(it => it.Any(other => other != thread), timeout: Patience);
   }
}
