using Xunit;

namespace Compze.Tessaging.IntegrationSpecifications;

///<summary>The collection of the specifications that hold every thread-pool thread of this process<br/>
/// (<see cref="Compze.Tests.Infrastructure.Threading.EveryThreadPoolThreadHeld"/>). A hold stalls everything else in the<br/>
/// process that needs the pool, so nothing else runs beside them.</summary>
[CollectionDefinition(nameof(SpecificationsHoldingEveryThreadPoolThread), DisableParallelization = true)]
#pragma warning disable CA1711 // Identifiers should not have incorrect suffix
public class SpecificationsHoldingEveryThreadPoolThread;
#pragma warning restore CA1711 // Identifiers should not have incorrect suffix
