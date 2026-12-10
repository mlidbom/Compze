using Compze.Internals.SystemCE._private;

namespace Compze.Internals.SystemCE;

///<summary>Reports the failures of work done over and over, such as a look at a database every half second, once for each run of<br/>
/// them rather than at every round: the first failure after a round that succeeded, each later failure that differs from the one<br/>
/// reported before it, and the round that succeeds after them.</summary>
///<remarks>Without it, work that fails at every round, as a look does while its database can't be reached, writes the same failure to<br/>
/// a log again and again; or, reported only once, hides a different failure later in the same run, and that the work recovered.<br/>
/// Neither .NET nor Microsoft.Extensions.Logging has anything that reports a run of failures once.</remarks>
///<remarks>Two failures are the same when they are of the same type, with the same message. So a failure whose message holds something<br/>
/// that changes at each round, such as a time, an id or a count, is reported at each round.<br/>
/// Rounds may be reported from any thread. Each report is decided under a lock, and its callback runs outside it, so a callback may<br/>
/// itself report a round. Rounds reported at once from several threads may have their callbacks run in another order than theirs.<br/>
/// <see cref="IFailuresReportedOncePerRunForEach{TThing}"/> does the same for each of several things, such as each of the files a look reads.</remarks>
public interface IFailuresReportedOncePerRun
{
   //review-naming: IFailuresReportedOncePerRun, Report, ARoundSucceeded, and New's parameters reportAFailure and reportTheRecovery.

   ///<summary>A round failed with <paramref name="failure"/>: reported, unless the run of failures under way reported the same failure last.</summary>
   void Report(Exception failure);

   ///<summary>A round succeeded: it ends the run of failures under way, if one is, and is reported as the recovery from it.</summary>
   void ARoundSucceeded();

   ///<summary>Reports the failures of work done over and over once for each run of them.</summary>
   ///<param name="reportAFailure">Reports a failure, such as by logging it whole.</param>
   ///<param name="reportTheRecovery">Reports that a round succeeded after a run of failures: null to report nothing of it.</param>
   static IFailuresReportedOncePerRun New(Action<Exception> reportAFailure, Action? reportTheRecovery = null) =>
      new FailuresReportedOncePerRun(reportAFailure, reportTheRecovery);
}
