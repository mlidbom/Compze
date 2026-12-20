using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Threading.ResourceAccess;

namespace Compze.Internals.SystemBX._private;

sealed class DeduplicatingFailureReporter : IDeduplicatingFailureReporter
{
   readonly IThreadShared<FailureRun> _run = IThreadShared.New(new FailureRun());
   readonly Action<Exception> _onFailure;
   readonly Action? _onRecovery;

   internal DeduplicatingFailureReporter(Action<Exception> onFailure, Action? onRecovery)
   {
      _onFailure = onFailure;
      _onRecovery = onRecovery;
   }

   public void Report(Exception failure)
   {
      if(_run.Locked(it => it.TryRecordFailure(failure))) _onFailure(failure);
   }

   public void ReportSuccess()
   {
      if(_run.Locked(it => it.TryEndRun())) _onRecovery?.Invoke();
   }
}

sealed class DeduplicatingFailureReporter<TKey> : IDeduplicatingFailureReporter<TKey> where TKey : notnull
{
   ///<summary>Each key's run of failures, while it is under way.</summary>
   readonly IThreadShared<Dictionary<TKey, FailureRun>> _activeFailureRuns;
   readonly Action<TKey, Exception> _onFailure;
   readonly Action<TKey>? _onRecovery;

   internal DeduplicatingFailureReporter(Action<TKey, Exception> onFailure, Action<TKey>? onRecovery, IEqualityComparer<TKey>? comparer)
   {
      _activeFailureRuns = IThreadShared.New(new Dictionary<TKey, FailureRun>(comparer));
      _onFailure = onFailure;
      _onRecovery = onRecovery;
   }

   public void Report(TKey key, Exception failure)
   {
      if(_activeFailureRuns.Locked(runs => runs.GetOrAddNewValue(key).TryRecordFailure(failure))) _onFailure(key, failure);
   }

   public void ReportSuccess(TKey key)
   {
      if(_activeFailureRuns.Locked(runs => runs.Remove(key))) _onRecovery?.Invoke(key);
   }

   public void Reset(TKey key) => _activeFailureRuns.Locked(runs => runs.Remove(key));
}
