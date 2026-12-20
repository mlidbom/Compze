using Compze.Internals.SystemBX._private;

namespace Compze.Internals.SystemBX;

///<summary>Reports the failures of work done over and over for each of several things, such as a reading of each file at every look,<br/>
/// once for each run of failures of each thing, as <see cref="IFailuresReportedOncePerRun"/> reports them for one.</summary>
///<remarks>It tracks a thing's run only while the run is under way: a thing whose work succeeds, or that is forgotten, takes no room.<br/>
/// Two failures are the same, and rounds may be reported from any thread, as <see cref="IFailuresReportedOncePerRun"/> says.</remarks>
///<typeparam name="TThing">What the work is done for, such as a file's path.</typeparam>
public interface IFailuresReportedOncePerRunForEach<in TThing> where TThing : notnull
{
   //review-naming: IFailuresReportedOncePerRunForEach, Report, ARoundSucceeded, Forget, and New's parameters reportAFailure and
   //   reportTheRecovery.

   ///<summary>A round of the work for <paramref name="thing"/> failed with <paramref name="failure"/>: reported, unless the thing's run of<br/>
   /// failures under way reported the same failure last.</summary>
   void Report(TThing thing, Exception failure);

   ///<summary>A round of the work for <paramref name="thing"/> succeeded: it ends the thing's run of failures under way, if one is, and is<br/>
   /// reported as the recovery from it.</summary>
   void ARoundSucceeded(TThing thing);

   ///<summary>Forgets <paramref name="thing"/>, as when it is gone, reporting nothing: a later failure of its work begins a run of failures<br/>
   /// anew.</summary>
   void Forget(TThing thing);
}

///<summary>Creates an <see cref="IFailuresReportedOncePerRunForEach{TThing}"/>.</summary>
public interface IFailuresReportedOncePerRunForEach
{
   ///<summary>Reports the failures of work done over and over for each of several things once for each run of failures of each.</summary>
   ///<param name="reportAFailure">Reports a failure of the work for a thing, such as by logging it whole.</param>
   ///<param name="reportTheRecovery">Reports that a round of the work for a thing succeeded after a run of failures: null to report<br/>
   /// nothing of it.</param>
   ///<param name="comparer">Which things are the same thing: <see cref="EqualityComparer{T}.Default"/> when null.</param>
   static IFailuresReportedOncePerRunForEach<TThing> New<TThing>(Action<TThing, Exception> reportAFailure,
                                                                 Action<TThing>? reportTheRecovery = null,
                                                                 IEqualityComparer<TThing>? comparer = null) where TThing : notnull =>
      new FailuresReportedOncePerRunForEach<TThing>(reportAFailure, reportTheRecovery, comparer);
}
