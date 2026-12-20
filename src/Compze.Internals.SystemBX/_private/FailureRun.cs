namespace Compze.Internals.SystemBX._private;

///<summary>The run of failures of work done over and over that is under way, known by the failure it reported last: none while the<br/>
/// rounds succeed. Two failures are the same when they are of the same type, with the same message.</summary>
sealed class FailureRun
{
   (Type Type, string Message)? _lastReportedFailure;

   ///<summary>Takes <paramref name="failure"/> into the run: whether it is to be reported, as it begins the run or differs from the<br/>
   /// failure reported last.</summary>
   internal bool TryRecordFailure(Exception failure)
   {
      var failed = (failure.GetType(), failure.Message);
      if(_lastReportedFailure == failed) return false;
      _lastReportedFailure = failed;
      return true;
   }

   ///<summary>Ends the run: whether one was under way.</summary>
   internal bool TryEndRun()
   {
      var hadFailures = _lastReportedFailure is not null;
      _lastReportedFailure = null;
      return hadFailures;
   }
}
