using Xunit;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>The collection of the specifications that check what the garbage collector collects, such as a type map nothing uses any<br/>
/// longer. Another specification running beside them could use a type map of equal declarations, which is the same map, and keep it<br/>
/// alive, so nothing else runs beside them.</summary>
[CollectionDefinition(nameof(SpecificationsOfWhatTheGarbageCollectorCollects), DisableParallelization = true)]
public class SpecificationsOfWhatTheGarbageCollectorCollects;
