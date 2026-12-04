namespace Compze.Tessaging.Administration._private;

///<summary>The capacity of the queues that tell observers of them.</summary>
sealed class AdministrationSettings
{
   internal int TeventQueueCapacity { get; set; } = 1000;
}
