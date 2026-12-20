using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Threading.ResourceAccess;

namespace Compze.Internals.SystemBX._private;

sealed class FailuresReportedOncePerRunForEach<TThing> : IFailuresReportedOncePerRunForEach<TThing> where TThing : notnull
{
   ///<summary>Each thing's run of failures, while it is under way.</summary>
   readonly IThreadShared<Dictionary<TThing, FailureRun>> _activeFailureRuns;
   readonly Action<TThing, Exception> _reportFailure;
   readonly Action<TThing>? _reportRecovery;

   internal FailuresReportedOncePerRunForEach(Action<TThing, Exception> reportFailure, Action<TThing>? reportRecovery, IEqualityComparer<TThing>? comparer)
   {
      _activeFailureRuns = IThreadShared.New(new Dictionary<TThing, FailureRun>(comparer));
      _reportFailure = reportFailure;
      _reportRecovery = reportRecovery;
   }

   public void Report(TThing thing, Exception failure)
   {
      if(_activeFailureRuns.Locked(runs => runs.GetOrAddNewValue(thing).TryRecordFailure(failure))) _reportFailure(thing, failure);
   }

   public void ARoundSucceeded(TThing thing)
   {
      if(_activeFailureRuns.Locked(runs => runs.Remove(thing))) _reportRecovery?.Invoke(thing);
   }

   public void Forget(TThing thing) => _activeFailureRuns.Locked(runs => runs.Remove(thing));
}
