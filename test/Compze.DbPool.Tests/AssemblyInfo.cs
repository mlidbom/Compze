//Has the last pools a test never disposed finalized at the end of the run, so that the project's AppContext switch fails the run on them.
[assembly: Xunit.AssemblyFixture(typeof(Compze.DbPool.Tests.Infrastructure.FinalizersRunAtTheEndOfTheTestRun))]
