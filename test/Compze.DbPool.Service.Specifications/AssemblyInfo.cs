//Each specification points this process's pools at a service of its own, through the environment variable every pool in the process reads.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
