using Compze.Must;
using Compze.Threading.Interprocess;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IProcessLock_;

public class Making_a_process_lock : ProcessLockSpecification
{
   [XF] public void over_a_file_in_a_folder_that_does_not_exist_throws_an_ArgumentException() =>
      Invoking(() => IProcessLock.New(new FileInfo(Path.Combine(LockDirectory.FullName, Guid.NewGuid().ToString(), "a.lock")))).Must().Throw<ArgumentException>();
}
