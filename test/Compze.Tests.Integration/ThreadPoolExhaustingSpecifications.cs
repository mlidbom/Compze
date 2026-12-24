using Compze.Threading.Testing;
using Xunit;

namespace Compze.Tests.Integration;

///<summary>The collection of the specifications that exhaust the thread pool of this process (<see cref="ExhaustedThreadPool"/>). That<br/>
/// stalls everything else in the process that needs the pool, so nothing else runs beside them.</summary>
[CollectionDefinition(nameof(ThreadPoolExhaustingSpecifications), DisableParallelization = true)]
public class ThreadPoolExhaustingSpecifications;
