using System.Text;
using Compze.Must;
using Compze.Threading.Interprocess;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IProcessLock_;

///<summary>Earlier Windows versions of <see cref="IProcessLock"/> opened the lock file for writing, shared it for reading,<br/>
/// and wrote their holder description into it. These specifications exercise that published format against the current API.</summary>
public class When_Windows_processes_use_different_versions_of_IProcessLock : ProcessLockSpecification
{
   const string WindowsFileFormat = "The Windows process lock's on-disk format changed.";

   [XF(Skip = WindowsFileFormat, SkipType = typeof(ProcessLockSpecification), SkipUnless = nameof(OnWindows))]
   public void an_earlier_holder_excludes_the_current_version_and_supplies_its_description_even_after_a_current_holder_has_released()
   {
      Lock.Take(Purpose, WaitTimeout.Zero).Dispose();
      const string earlierDescription = "an earlier holder's description";
      using(var earlierHolder = TakeAsAnEarlierVersion())
      {
         earlierHolder.SetLength(0);
         earlierHolder.Write(Encoding.UTF8.GetBytes(earlierDescription));
         earlierHolder.Flush();
         Lock.TryTake(Purpose, WaitTimeout.Zero).Must().BeNull();
         Lock.LastHoldersDescription().Must().Be(earlierDescription);
      }

      Lock.LastHoldersDescription().Must().Be(earlierDescription);
      using var successor = Lock.Take(Purpose, WaitTimeout.Zero);
      Lock.LastHoldersDescription().Must().Contain(Purpose);
   }

   [XF(Skip = WindowsFileFormat, SkipType = typeof(ProcessLockSpecification), SkipUnless = nameof(OnWindows))]
   public void a_current_holder_excludes_an_earlier_version_until_it_releases()
   {
      using(Lock.Take(Purpose, WaitTimeout.Zero))
      {
         Invoking(() => TakeAsAnEarlierVersion().Dispose()).Must().Throw<IOException>()
                                                           .Which.HResult.Must().Be(unchecked((int)0x80070020));
      }

      using var successor = TakeAsAnEarlierVersion();
   }

   FileStream TakeAsAnEarlierVersion() =>
      File.Open(Path.Combine(LockDirectory.FullName, $"{LockName}.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
}
