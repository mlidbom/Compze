namespace Compze.Internals.SystemCE._private;

///<summary>The run of failures of work done over and over that is under way, known by the failure it reported last: none while the<br/>
/// rounds succeed. Two failures are the same when they are of the same type, with the same message.</summary>
sealed class RunOfFailures
{
   (Type Type, string Message)? _reportedLast;

   ///<summary>Takes <paramref name="failure"/> into the run: whether it is to be reported, as it begins the run or differs from the<br/>
   /// failure reported last.</summary>
   internal bool Takes(Exception failure)
   {
      var failed = (failure.GetType(), failure.Message);
      if(_reportedLast == failed) return false;
      _reportedLast = failed;
      return true;
   }

   ///<summary>Ends the run: whether one was under way.</summary>
   internal bool Ends()
   {
      var wasUnderWay = _reportedLast is not null;
      _reportedLast = null;
      return wasUnderWay;
   }
}
