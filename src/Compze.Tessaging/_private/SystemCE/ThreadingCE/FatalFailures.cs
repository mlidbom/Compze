using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging._private.SystemCE.ThreadingCE;

///<summary>Where Compze's own background machinery reports a failure it can't go on from: a dispatch loop, a delivery loop<br/>
/// or a background task that ended on an exception nothing in it expects, a reconciliation pass that failed for a reason<br/>
/// other than a peer it couldn't reach, the process lock lost under its holder. An endpoint stops at once on the first one:<br/>
/// see <see cref="Endpoint"/>.</summary>
///<remarks>A handler's or an observer's failure is not one of these: it is the application's code failing, with a policy of<br/>
/// its own, and goes to <see cref="IBackgroundExceptionReporter"/>.</remarks>
///<remarks>A container with the LocalTessagingEngine alone has no lifecycle to stop, so there a fatal failure is only logged<br/>
/// and kept.</remarks>
class FatalFailures
{
   internal static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<FatalFailures>().CreatedBy(() => new FatalFailures()));

   readonly IThreadShared<List<Exception>> _reported = IThreadShared.New(new List<Exception>());
   readonly TaskCompletionSource _firstReported = new(TaskCreationOptions.RunContinuationsAsynchronously);

   ///<summary>Reports <paramref name="fatalFailure"/>, and returns at once: the endpoint stops on a task of its own, so a loop<br/>
   /// that reports what ends it can go on to end, which stopping the endpoint waits for.</summary>
   internal void Report(Exception fatalFailure)
   {
      _reported.Locked(it => it.Add(fatalFailure));
      this.Log().Critical(fatalFailure, "A fatal failure: the endpoint stops.");
      _firstReported.TrySetResult();
   }

   ///<summary>Completes when the first fatal failure is reported. Its continuations never run on the reporting thread.</summary>
   internal Task FirstReported => _firstReported.Task;

   ///<summary>Every fatal failure reported so far, in the order they were reported.</summary>
   internal IReadOnlyList<Exception> Reported => _reported.Locked(it => (IReadOnlyList<Exception>)[..it]);
}
