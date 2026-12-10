using Compze.Threading.ResourceAccess;

namespace Compze.Internals.SystemCE._private;

sealed class FailuresReportedOncePerRun : IFailuresReportedOncePerRun
{
   readonly IThreadShared<RunOfFailures> _run = IThreadShared.New(new RunOfFailures());
   readonly Action<Exception> _reportAFailure;
   readonly Action? _reportTheRecovery;

   internal FailuresReportedOncePerRun(Action<Exception> reportAFailure, Action? reportTheRecovery)
   {
      _reportAFailure = reportAFailure;
      _reportTheRecovery = reportTheRecovery;
   }

   public void Report(Exception failure)
   {
      if(_run.Locked(it => it.Takes(failure))) _reportAFailure(failure);
   }

   public void ARoundSucceeded()
   {
      if(_run.Locked(it => it.Ends())) _reportTheRecovery?.Invoke();
   }
}
