using System.Runtime.CompilerServices;
using Compze.DbPool.Sqlite;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using Compze.xUnitBDD;

namespace Compze.DbPool.Tests.PoolsNeverDisposed;

///<summary>What the specifications of a pool never disposed have a process of its own do, through <see cref="ExplicitTestInAChildProcess"/>:<br/>
/// create a pool, drop it undisposed, and have the garbage collector finalize it. Each is explicit, so that no ordinary test run runs it.</summary>
public class PoolsNeverDisposedInAChildProcess
{
   ///<summary>The AppContext switch that makes a pool never disposed end the process, which this test project turns on in its project file.</summary>
   internal const string FailFastSwitch = "Compze.DbPool.FailFastOnAPoolNeverDisposed";

   [XF(Explicit = true)] public void drop_a_pool_undisposed_with_the_switch_on()
   {
      AppContext.SetSwitch(FailFastSwitch, isEnabled: true);
      CreateAPoolAndDropIt();
      FinalizeWhatWasDropped();
   }

   [XF(Explicit = true)] public void drop_a_pool_undisposed_with_the_switch_off()
   {
      AppContext.SetSwitch(FailFastSwitch, isEnabled: false);
      CreateAPoolAndDropIt();
      FinalizeWhatWasDropped();
   }

   ///<summary>Not inlined, so that nothing in the calling method holds on to the pool.</summary>
   [MethodImpl(MethodImplOptions.NoInlining)] static void CreateAPoolAndDropIt() => _ = IDbPool.SqliteMemory();

   static void FinalizeWhatWasDropped()
   {
      GC.Collect();
      GC.WaitForPendingFinalizers();
   }
}
