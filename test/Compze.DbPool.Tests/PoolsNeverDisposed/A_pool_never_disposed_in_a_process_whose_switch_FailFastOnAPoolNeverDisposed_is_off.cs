using Compze.Must;
using Compze.DbPool.Tests.Infrastructure;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using Compze.xUnitBDD;

namespace Compze.DbPool.Tests.PoolsNeverDisposed;

///<summary>A pool dropped undisposed, in a process whose AppContext switch <c>Compze.DbPool.FailFastOnAPoolNeverDisposed</c> is off, once the<br/>
/// garbage collector finalizes it: as in a consumer's process, unless it turns the switch on.</summary>
public class A_pool_never_disposed_in_a_process_whose_switch_FailFastOnAPoolNeverDisposed_is_off : UniversalTestBase
{
   string _output = "";

   protected override async Task InitializeAsyncInternal() =>
      _output = await ExplicitTestInAChildProcess.RunAsync(typeof(PoolsNeverDisposedInAChildProcess),
                                                           nameof(PoolsNeverDisposedInAChildProcess.drop_a_pool_undisposed_with_the_switch_off),
                                                           TimeSpan.FromMinutes(1));

   [XF] public void says_on_standard_error_that_a_pool_was_never_disposed_and_how_to_learn_where_it_was_created() =>
      _output.Must().Contain("Compze.DbPool: a pool was never disposed")
             .Contain($"Turn on the AppContext switch {PoolsNeverDisposedInAChildProcess.FailFastSwitch}");

   [XF] public void leaves_the_process_running() =>
      _output.Must().Contain(ExplicitTestInAChildProcess.SummaryOfOnePassingTest);
}
