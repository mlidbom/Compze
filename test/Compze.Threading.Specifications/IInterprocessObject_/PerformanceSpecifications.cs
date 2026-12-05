using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Internals.SystemCE;
using Compze.Internals.Testing.Performance;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class PerformanceSpecifications : UniversalTestBase
{
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

   readonly IInterprocessObject<SharedObject> _shared;

   public PerformanceSpecifications() => _shared = InterprocessObjectIn.Open(_directory.Name, new SharedObjectSerializer(), () => new SharedObject(), maxBytes: 4 * 1024, _directory);

   protected override void DisposeInternal()
   {
      _shared.Dispose();
      _directory.Delete(recursive: true);
   }

   [XF] public void Read_runs_single_threaded_60_times_in_50_milliseconds()
      => TimeAsserter.Execute(() => _shared.Read(_ => {}), iterations: 60, maxTotal: 50.Milliseconds());

   [XF] public void Read_runs_multi_threaded_75_times_in_50_milliseconds() =>
      TimeAsserter.ExecuteThreaded(() => _shared.Read(_ => {}), iterations: 75, maxTotal: 50.Milliseconds());

   [XF] public void Update_runs_single_threaded_16_times_in_50_milliseconds() =>
      TimeAsserter.Execute(() => _shared.Update(it => it.Name = ""), iterations: 16, maxTotal: 50.Milliseconds(), maxTries: 10);

   [XF] public void Update_runs_multi_threaded_15_times_in_50_milliseconds() =>
      TimeAsserter.ExecuteThreaded(() => _shared.Update(it => it.Name = ""), iterations: 15, maxTotal: 50.Milliseconds(), maxTries: 10);
}
