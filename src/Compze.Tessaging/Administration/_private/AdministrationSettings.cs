using Compze.Abstractions.Time;

namespace Compze.Tessaging.Administration._private;

///<summary>The clock used to mark failed tessages and the capacity of the queues that tell observers of them.</summary>
sealed class AdministrationSettings
{
   internal IUtcTimeTimeSource? TimeSource { get; set; }
   internal DateTime UtcNow => (TimeSource?.UtcNow ?? UtcTimeSource.UtcNow).TruncateToMicroseconds();
   internal int TeventQueueCapacity { get; set; } = 1000;
}
