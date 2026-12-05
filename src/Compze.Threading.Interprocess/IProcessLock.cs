namespace Compze.Threading.Interprocess;

///<summary>A lock that one holder at a time can take, whichever process on the machine it is in: every <see cref="IProcessLock"/> made over<br/>
/// the same file is the same lock, and different files are different locks. Taking it returns an <see cref="IProcessLockHold"/>, and disposing the hold releases it.</summary>
///<remarks>A hold belongs to no thread, unlike a lock on an <see cref="IMutex"/>, which only the thread that took it can release. Any thread may<br/>
/// dispose it, so async code can hold it across awaits, and an xUnit fixture can take it as it is created and release it as it is disposed.<br/>
/// When the holder's process dies, the operating system releases the lock, so a process that crashed or was killed never leaves it held.<br/>
/// Waiting to take it is limited by a <see cref="WaitTimeout"/>, not a <see cref="LockTimeout"/>: a holder may rightly hold it for minutes, so a<br/>
/// long wait is no sign of a deadlock. Whoever gives up waiting is told what the lock is held for, by which process, and since when.</remarks>
///<remarks>The lock is its file, which a holder keeps open in a way that keeps every other holder out. A wait<br/>
/// tries to open it every 50 milliseconds, so the lock isn't fair: whoever tries first after a release takes it. Nor is it reentrant: a second<br/>
/// take waits for the first hold like any other, even in the same process, on the same thread.<br/>
/// On Windows the holder opens the file for reading and locks one byte beyond its contents. An ordinary reader can read the entire file<br/>
/// throughout a hand-over. Earlier Windows versions held the file open for writing. The two versions exclude each other in either order.<br/>
/// On Unix .NET locks the file with <c>flock</c>. Taking the lock there checks that the file keeps a second holder out and throws if it<br/>
/// cannot, for example when .NET file locking is disabled. On every platform the holder writes its description in <c>{file}.holder</c><br/>
/// beside the lock file. An earlier Windows version reads only the description in the lock file and can miss the current holder's description.<br/>
/// Nothing may delete the lock file while it can be held: on Unix a holder of a deleted file keeps out no one who creates it anew. So its folder<br/>
/// must be one that nothing cleans of files in use, and <see cref="IProcessLock"/> never deletes the file.</remarks>
public partial interface IProcessLock
{
   //review-naming: IProcessLock, after Tessaging's "endpoint process lock". Not a "gate": IThreadGate means a test tool there.
   //review-naming: IProcessLock.New, the factory, as IMonitor.New is named.
   //review-naming: purpose, the parameter of the four takes that says what the lock is to be held for.
   //review-naming: TryTake, Take, TryTakeAsync and TakeAsync, the four takes, as the brief named them.
   //review-naming: LastHoldersDescription, for what the holder that took the lock last wrote of itself.

   ///<summary>The lock that <paramref name="file"/> is, whose folder must exist: every process that takes the lock over that file takes the same lock.<br/>
   /// Who can take it is who can write files in its folder: in a folder of a user's own, it is a lock for that user's processes.</summary>
   ///<remarks>The operating system locks the file itself, so any path to it is the same lock: two spellings of one path, and a link to it too.</remarks>
   public static IProcessLock New(FileInfo file) => new ProcessLock(file);

   ///<summary>Takes the lock for <paramref name="purpose"/> as soon as no other holder holds it, and returns the hold, whose disposal releases it:<br/>
   /// or returns null if another holder still holds it when <paramref name="waitTimeout"/> has passed. <see cref="WaitTimeout.Zero"/> gives an<br/>
   /// immediate answer. <paramref name="purpose"/> says what the lock is to be held for, to those who wait for it meanwhile.</summary>
   IProcessLockHold? TryTake(string purpose, WaitTimeout waitTimeout, CancellationToken cancellationToken = default);

   ///<summary>As <see cref="TryTake"/>, but throws a <see cref="TimeoutException"/> saying what the lock is held for, by which process, and since<br/>
   /// when, if another holder still holds it when <paramref name="waitTimeout"/> has passed.</summary>
   IProcessLockHold Take(string purpose, WaitTimeout waitTimeout, CancellationToken cancellationToken = default);

   ///<summary>As <see cref="TryTake"/>, holding no thread while it waits.</summary>
   Task<IProcessLockHold?> TryTakeAsync(string purpose, WaitTimeout waitTimeout, CancellationToken cancellationToken = default);

   ///<summary>As <see cref="Take"/>, holding no thread while it waits.</summary>
   Task<IProcessLockHold> TakeAsync(string purpose, WaitTimeout waitTimeout, CancellationToken cancellationToken = default);

   ///<summary>What the holder that took the lock last wrote of itself as it took it: what it holds the lock for, which process it is, on which<br/>
   /// machine, and since when, such as <c>for running the hub, by process 4242 (Hub) on WORKSTATION, since 2026-11-26 10:15:00 +01:00</c>, the<br/>
   /// words a <see cref="Take"/> that gives up says it in. Null if no holder has written it yet, as when one took the lock this instant.<br/>
   /// For whoever is refused the lock, to say who holds it in words of its own.</summary>
   ///<remarks>A holder's release leaves what it wrote, so beside a free lock this describes the holder that released it last: read it when<br/>
   /// a take is refused, which means the lock is held.</remarks>
   string? LastHoldersDescription();
}
