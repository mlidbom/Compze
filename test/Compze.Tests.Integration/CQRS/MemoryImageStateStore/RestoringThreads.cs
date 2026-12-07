using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The threads that the restores of a container's <see cref="ThreadRecordingVocab"/>s ran on since a specification began recording them: a<br/>
/// singleton service of the container, which each restore tells. It can have each restore wait until one has run on another thread, so that<br/>
/// a load that restores on several threads at once shows it, whatever the timing, and one that doesn't fails after a while.</summary>
sealed class RestoringThreads
{
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(30);

   readonly IAwaitableThreadShared<HashSet<int>> _threads = IAwaitableThreadShared.New(new HashSet<int>());
   bool _eachRestoreWaitsForOneOnAnotherThread;

   ///<summary>The threads that restores ran on since <see cref="BeginRecording"/>.</summary>
   internal IReadOnlyList<int> Threads => _threads.Read(it => it.Order().ToList());

   ///<summary>Forgets the threads recorded so far, such as those of a unit of work's copies, and records anew: with each restore from now<br/>
   /// on waiting until one has run on another thread if <paramref name="eachRestoreWaitsForOneOnAnotherThread"/>.</summary>
   internal void BeginRecording(bool eachRestoreWaitsForOneOnAnotherThread)
   {
      _threads.Update(it => it.Clear());
      _eachRestoreWaitsForOneOnAnotherThread = eachRestoreWaitsForOneOnAnotherThread;
   }

   internal void Restoring()
   {
      var thread = Environment.CurrentManagedThreadId;
      _threads.Update(it => it.Add(thread));
      if(_eachRestoreWaitsForOneOnAnotherThread) _threads.Await(it => it.Any(other => other != thread), timeout: Patience);
   }
}
