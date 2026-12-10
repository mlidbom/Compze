using Compze.SystemCE.CollectionsCE.GenericCE;
using Compze.Threading.ResourceAccess;

namespace Compze.Internals.SystemCE._private;

sealed class FailuresReportedOncePerRunForEach<TThing> : IFailuresReportedOncePerRunForEach<TThing> where TThing : notnull
{
   ///<summary>Each thing's run of failures, while it is under way.</summary>
   readonly IThreadShared<Dictionary<TThing, RunOfFailures>> _runsUnderWay;
   readonly Action<TThing, Exception> _reportAFailure;
   readonly Action<TThing>? _reportTheRecovery;

   internal FailuresReportedOncePerRunForEach(Action<TThing, Exception> reportAFailure, Action<TThing>? reportTheRecovery, IEqualityComparer<TThing>? comparer)
   {
      _runsUnderWay = IThreadShared.New(new Dictionary<TThing, RunOfFailures>(comparer));
      _reportAFailure = reportAFailure;
      _reportTheRecovery = reportTheRecovery;
   }

   public void Report(TThing thing, Exception failure)
   {
      if(_runsUnderWay.Locked(runs => runs.GetOrAddNewValue(thing).Takes(failure))) _reportAFailure(thing, failure);
   }

   public void ARoundSucceeded(TThing thing)
   {
      if(_runsUnderWay.Locked(runs => runs.Remove(thing))) _reportTheRecovery?.Invoke(thing);
   }

   public void Forget(TThing thing) => _runsUnderWay.Locked(runs => runs.Remove(thing));
}
