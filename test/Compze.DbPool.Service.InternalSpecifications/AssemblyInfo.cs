//Each specification points this process's pools at a service of its own, through the environment variable every pool in the process reads.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
//Has the last pools a test never disposed finalized at the end of the run, so that the project's AppContext switch fails the run on them.
[assembly: Xunit.AssemblyFixture(typeof(Compze.DbPool.Tests.Infrastructure.FinalizersRunAtTheEndOfTheTestRun))]
