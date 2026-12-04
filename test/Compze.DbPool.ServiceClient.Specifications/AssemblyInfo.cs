//The specifications change what every pool in the process reads: the environment variable COMPOSABLE_DBPOOL_SERVICE, and the project's setting.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
