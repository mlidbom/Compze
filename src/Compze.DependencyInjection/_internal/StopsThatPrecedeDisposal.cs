using Compze.SystemBX;
using Compze.DependencyInjection._private;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection._internal;

///<summary>The stops a container runs as the first step of its disposal, while it still begins scopes: those of the singletons whose<br/>
/// stop needs the container, such as one that runs the work it has left in scopes of its own. Such a singleton adds its stop here as<br/>
/// it is created, so only what was created is stopped. The same rule applies to asynchronous cleanup left by a<br/>
/// synchronous runner. The container must join it before disposing the components of the root.</summary>
///<remarks>Every container has one of its own, which its builder registers in it: a clone or a child container doesn't copy it.<br/>
/// <see cref="DependencyInjectionContainer"/> runs them before it disposes its components, which it disposes even when a stop fails,<br/>
/// and then throws the failures.</remarks>
sealed class StopsThatPrecedeDisposal
{
   readonly IThreadShared<List<IStopBeforeDisposal>> _stopsNotYetRun = IThreadShared.New(new List<IStopBeforeDisposal>());

   ///<summary>Has the container run <paramref name="stop"/> as the first step of its disposal.</summary>
   internal void Add(IStopBeforeDisposal stop) => _stopsNotYetRun.Locked(it => it.Add(stop));

   internal void TrackScopeDisposal(Task disposal)
   {
      if(disposal.IsCompletedSuccessfully) return;
      var pending = new PendingScopeDisposal(disposal);
      Add(pending);
      _ = pending.ForgetAfterSuccessAsync(() => _stopsNotYetRun.Locked(it => it.Remove(pending)));
   }

   internal void AssertAllStopped() => _stopsNotYetRun.Locked(stops =>
   {
      foreach(var stop in stops) stop.AssertStopped();
   });

   internal void ReportFailuresLeftForDisposal()
   {
      var failures = new FailureGatherer();
      foreach(var stop in TakeTheStopsNotYetRun())
         failures.Run(stop.ReportFailuresLeftForDisposal);
      failures.ThrowIfAny(SeveralStopsFailed);
   }

   const string SeveralStopsFailed = "Several of the stops a container runs as the first step of its disposal failed.";

   ///<summary>Runs every stop added, the latest added first, each even when another fails, and then throws their failures: one as<br/>
   /// itself, several as an <see cref="AggregateException"/>. A stop added while they run, by a singleton created meanwhile, runs too.<br/>
   /// With no stop to run, it completes on the calling thread.</summary>
   internal async Task RunAsync()
   {
      var failures = new FailureGatherer();
      while(TakeTheStopsNotYetRun() is { Count: > 0 } stops)
         foreach(var stop in stops)
            await failures.RunAsync(stop.StopForTheContainersDisposalAsync).caf();

      failures.ThrowIfAny(SeveralStopsFailed);
   }

   IReadOnlyList<IStopBeforeDisposal> TakeTheStopsNotYetRun() => _stopsNotYetRun.Locked(it =>
   {
      IReadOnlyList<IStopBeforeDisposal> latestFirst = [..Enumerable.Reverse(it)];
      it.Clear();
      return latestFirst;
   });
}
