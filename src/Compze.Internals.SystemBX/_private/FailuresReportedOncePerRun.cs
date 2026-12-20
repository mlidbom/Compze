using Compze.Threading.ResourceAccess;

namespace Compze.Internals.SystemBX._private;

sealed class FailuresReportedOncePerRun : IFailuresReportedOncePerRun
{
   readonly IThreadShared<FailureRun> _run = IThreadShared.New(new FailureRun());
   readonly Action<Exception> _reportFailure;
   readonly Action? _reportRecovery;

   internal FailuresReportedOncePerRun(Action<Exception> reportFailure, Action? reportRecovery)
   {
      _reportFailure = reportFailure;
      _reportRecovery = reportRecovery;
   }

   public void Report(Exception failure)
   {
      if(_run.Locked(it => it.TryRecordFailure(failure))) _reportFailure(failure);
   }

   public void ARoundSucceeded()
   {
      if(_run.Locked(it => it.TryEndRun())) _reportRecovery?.Invoke();
   }
}
