using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess;
using Compze.Threading.Specifications.TestInfrastructure;

namespace Compze.Threading.Specifications.IProcessLock_;

///<summary>What the specifications of <see cref="IProcessLock"/> start from: a lock over a file no other specification, nor another run of this one,<br/>
/// uses, in a temporary directory of its own. Teardown releases the holds taken through <see cref="Holding"/> and deletes the directory.</summary>
public abstract class ProcessLockSpecification : UniversalTestBase
{
   public static bool OnWindows => OperatingSystem.IsWindows();

   ///<summary>How long a specification waits for something that should happen: only a broken implementation takes this long.</summary>
   protected static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   ///<summary>What the specifications take the lock for, which those who wait for it are told.</summary>
   protected const string Purpose = "specifying IProcessLock";

   protected DirectoryInfo LockDirectory { get; } = Directory.CreateTempSubdirectory("compze-process-lock-");

   readonly List<IProcessLockHold> _holds = [];

   protected ProcessLockSpecification() => Lock = AnotherInstanceOfTheLock();

   protected FileInfo LockFile => new(Path.Combine(LockDirectory.FullName, $"{LockDirectory.Name}.lock"));

   protected IProcessLock Lock { get; }

   ///<summary>Another <see cref="IProcessLock"/> over the same file as <see cref="Lock"/>, made as another process would make it.</summary>
   protected IProcessLock AnotherInstanceOfTheLock() => IProcessLock.New(LockFile);

   ///<summary>Returns <paramref name="hold"/>, to be released as the specification ends, if it isn't null.</summary>
   protected IProcessLockHold? Holding(IProcessLockHold? hold)
   {
      if(hold != null) _holds.Add(hold);
      return hold;
   }

   protected override async Task DisposeAsyncInternal()
   {
      _holds.ForEach(it => it.Dispose());
      await DirectoryUsedByAChildProcess.DeleteAsync(LockDirectory, Patience);
      await base.DisposeAsyncInternal();
   }
}
