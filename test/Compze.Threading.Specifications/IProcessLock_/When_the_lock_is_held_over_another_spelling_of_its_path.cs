using Compze.Must;
using Compze.Threading.Interprocess;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.IProcessLock_;

///<summary>The file is the lock, so a lock made over another spelling of its path is the same lock.</summary>
public class When_the_lock_is_held_over_another_spelling_of_its_path : ProcessLockSpecification
{
   public When_the_lock_is_held_over_another_spelling_of_its_path() => Holding(Lock.Take(Purpose, WaitTimeout.Zero));

   IProcessLockHold? TryTakingItOver(string spellingOfItsPath) => Holding(IProcessLock.New(new FileInfo(spellingOfItsPath)).TryTake(Purpose, WaitTimeout.Zero));

   [XF] public void a_lock_over_its_path_spelled_with_a_parent_folder_segment_is_not_taken() =>
      TryTakingItOver(Path.Combine(LockDirectory.FullName, "elsewhere", "..", LockFile.Name)).Must().BeNull();

   [XF] public void a_lock_over_its_path_spelled_relative_to_the_current_directory_is_not_taken() =>
      TryTakingItOver(Path.GetRelativePath(Environment.CurrentDirectory, LockFile.FullName)).Must().BeNull();

   [XF(Skip = "Only Windows' file systems ignore case.", SkipType = typeof(ProcessLockSpecification), SkipUnless = nameof(OnWindows))]
   public void on_Windows_a_lock_over_its_path_spelled_in_capitals_is_not_taken() =>
      TryTakingItOver(LockFile.FullName.ToUpperInvariant()).Must().BeNull();
}
