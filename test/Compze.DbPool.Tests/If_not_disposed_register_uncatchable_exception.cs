using Compze.DbPool.SystemCE;
using Compze.DependencyInjection;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Must;

using Compze.SystemCE;
using Compze.DbPool.Tests.SystemCE;
using Xunit;

namespace Compze.DbPool.Tests;

[Collection(nameof(NonParallelCollection))]
public class If_not_disposed_ : DbPoolTestBase
{
   [PCT] public void Register_uncatchable_exception() =>
      StrictlyManagedResources.SuppressLoggingWhileExecuting(() =>
                                                                UncatchableExceptionsGatherer.TestingMonitor.Locked(() =>
                                                                   TheUncatchableExceptionsGathered.By(() => _ = CreateContainer().Resolve<IDbPool>())
                                                                                                   .Must().HaveCount(1)));
}

