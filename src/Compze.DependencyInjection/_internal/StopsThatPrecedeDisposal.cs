using System.Runtime.ExceptionServices;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection._internal;

///<summary>The stops a container runs as the first step of its disposal, while it still begins scopes: those of the singletons whose<br/>
/// stop needs the container, such as one that runs the work it has left in scopes of its own. Such a singleton adds its stop here as<br/>
/// it is created, so only what was created is stopped.</summary>
///<remarks>Every container has one of its own, which its builder registers in it: a clone or a child container doesn't copy it.<br/>
/// <see cref="DependencyInjectionContainer"/> runs them before it disposes its components, which it disposes even when a stop fails,<br/>
/// and then throws the failures.</remarks>
sealed class StopsThatPrecedeDisposal
{
   readonly IThreadShared<List<Func<Task>>> _stopsNotYetRun = IThreadShared.New(new List<Func<Task>>());

   ///<summary>Has the container run <paramref name="stop"/> as the first step of its disposal.</summary>
   internal void Add(Func<Task> stop) => _stopsNotYetRun.Locked(it => it.Add(stop));

   ///<summary>Runs every stop added, the latest added first, each even when another fails, and then throws their failures: one as<br/>
   /// itself, several as an <see cref="AggregateException"/>. A stop added while they run, by a singleton created meanwhile, runs too.<br/>
   /// With no stop to run, it completes on the calling thread.</summary>
   internal async Task RunAsync()
   {
      List<Exception> failures = [];
      while(TakeTheStopsNotYetRun() is { Count: > 0 } stops)
      {
         foreach(var stop in stops)
         {
            try
            {
               await stop().caf();
            }
#pragma warning disable CA1031 // Every stop runs, and every failure is thrown once they have all run.
            catch(Exception failure)
#pragma warning restore CA1031
            {
               failures.Add(failure);
            }
         }
      }

      switch(failures.Count)
      {
         case 0:
            return;
         case 1:
            ExceptionDispatchInfo.Throw(failures[0]);
            return;
         default:
            throw new AggregateException(failures);
      }
   }

   IReadOnlyList<Func<Task>> TakeTheStopsNotYetRun() => _stopsNotYetRun.Locked(it =>
   {
      IReadOnlyList<Func<Task>> latestFirst = [..Enumerable.Reverse(it)];
      it.Clear();
      return latestFirst;
   });
}
