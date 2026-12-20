using Compze.Internals.SystemBX._private;

namespace Compze.Internals.SystemBX;

///<summary>Reports the failures of work done over and over, such as a poll of a database every half second, once for each run of<br/>
/// them rather than at every round: the first failure after a round that succeeded, each later failure that differs from the one<br/>
/// reported before it, and the round that succeeds after them.</summary>
///<remarks>Without it, work that fails at every round, as a poll does while its database can't be reached, writes the same failure to<br/>
/// a log again and again; or, reported only once, hides a different failure later in the same run, and that the work recovered.<br/>
/// Neither .NET nor Microsoft.Extensions.Logging has anything that reports a run of failures once.</remarks>
///<remarks>Two failures are the same when they are of the same type, with the same message. So a failure whose message holds something<br/>
/// that changes at each round, such as a time, an id or a count, is reported at each round.<br/>
/// Rounds may be reported from any thread. Each report is decided under a lock, and its callback runs outside it, so a callback may<br/>
/// itself report a round. Rounds reported at once from several threads may have their callbacks run in another order than theirs.<br/>
/// <see cref="IDeduplicatingFailureReporter{TKey}"/> does the same for each of several things, such as each of the files a poll reads.</remarks>
public interface IDeduplicatingFailureReporter
{
   ///<summary>A round failed with <paramref name="failure"/>: reported, unless the run of failures under way reported the same failure last.</summary>
   void Report(Exception failure);

   ///<summary>A round succeeded: it ends the run of failures under way, if one is, and is reported as the recovery from it.</summary>
   void ReportSuccess();

   ///<summary>Reports the failures of work done over and over once for each run of them.</summary>
   ///<param name="onFailure">Reports a failure, such as by logging it whole.</param>
   ///<param name="onRecovery">Reports that a round succeeded after a run of failures: null to report nothing of it.</param>
   static IDeduplicatingFailureReporter New(Action<Exception> onFailure, Action? onRecovery = null) =>
      new DeduplicatingFailureReporter(onFailure, onRecovery);

   ///<summary>Reports the failures of work done over and over for each of several things once for each run of failures of each:<br/>
   /// an <see cref="IDeduplicatingFailureReporter{TKey}"/>.</summary>
   ///<param name="onFailure">Reports a failure of the work for a key, such as by logging it whole.</param>
   ///<param name="onRecovery">Reports that a round of the work for a key succeeded after a run of failures: null to report<br/>
   /// nothing of it.</param>
   ///<param name="comparer">Which keys are the same key: <see cref="EqualityComparer{T}.Default"/> when null.</param>
   ///<typeparam name="TKey">What the work is done for, such as a file's path.</typeparam>
   static IDeduplicatingFailureReporter<TKey> New<TKey>(Action<TKey, Exception> onFailure,
                                                        Action<TKey>? onRecovery = null,
                                                        IEqualityComparer<TKey>? comparer = null) where TKey : notnull =>
      new DeduplicatingFailureReporter<TKey>(onFailure, onRecovery, comparer);
}

///<summary>Reports the failures of work done over and over for each of several things, such as a reading of each file at every poll,<br/>
/// once for each run of failures of each thing, as <see cref="IDeduplicatingFailureReporter"/> reports them for one.<br/>
/// <see cref="IDeduplicatingFailureReporter.New{TKey}"/> creates one.</summary>
///<remarks>It tracks a key's run only while the run is under way: a key whose work succeeds, or that is reset, takes no room.<br/>
/// Two failures are the same, and rounds may be reported from any thread, as <see cref="IDeduplicatingFailureReporter"/> says.</remarks>
///<typeparam name="TKey">What the work is done for, such as a file's path.</typeparam>
public interface IDeduplicatingFailureReporter<in TKey> where TKey : notnull
{
   ///<summary>A round of the work for <paramref name="key"/> failed with <paramref name="failure"/>: reported, unless the key's run of<br/>
   /// failures under way reported the same failure last.</summary>
   void Report(TKey key, Exception failure);

   ///<summary>A round of the work for <paramref name="key"/> succeeded: it ends the key's run of failures under way, if one is, and is<br/>
   /// reported as the recovery from it.</summary>
   void ReportSuccess(TKey key);

   ///<summary>Ends the tracking of <paramref name="key"/>, as when what it stands for is gone, reporting nothing: a later failure of its<br/>
   /// work begins a run of failures anew.</summary>
   void Reset(TKey key);
}
