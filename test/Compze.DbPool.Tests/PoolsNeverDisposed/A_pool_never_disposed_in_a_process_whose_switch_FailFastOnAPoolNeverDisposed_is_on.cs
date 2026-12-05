using Compze.Must;
using Compze.DbPool.Tests.Infrastructure;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using Compze.xUnitBDD;

namespace Compze.DbPool.Tests.PoolsNeverDisposed;

///<summary>A pool dropped undisposed, in a process whose AppContext switch <c>Compze.DbPool.FailFastOnAPoolNeverDisposed</c> is on, once the<br/>
/// garbage collector finalizes it: as in DbPool's own test runs, which then fail on a pool that a test never disposed.</summary>
public class A_pool_never_disposed_in_a_process_whose_switch_FailFastOnAPoolNeverDisposed_is_on : UniversalTestBase
{
   string _output = "";

   protected override async Task InitializeAsyncInternal() =>
      _output = await ExplicitTestInAChildProcess.RunAsync(typeof(PoolsNeverDisposedInAChildProcess),
                                                           nameof(PoolsNeverDisposedInAChildProcess.drop_a_pool_undisposed_with_the_switch_on),
                                                           TimeSpan.FromMinutes(1));

   [XF] public void ends_the_process_before_the_test_that_dropped_it_ends() =>
      _output.Must().NotContain(ExplicitTestInAChildProcess.SummaryOfOnePassingTest);

   [XF] public void says_on_standard_error_that_a_pool_was_never_disposed_naming_the_method_that_created_it() =>
      _output.Must().Contain("Compze.DbPool: a pool was never disposed")
             .Contain($"{nameof(PoolsNeverDisposedInAChildProcess)}.CreateAPoolAndDropIt()");
}
