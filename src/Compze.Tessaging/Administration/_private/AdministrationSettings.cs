namespace Compze.Tessaging.Administration._private;

///<summary>Limits the publishing and observer queues for administration tevents.</summary>
sealed class AdministrationSettings
{
   internal int TeventQueueCapacity { get; set; } = 1000;
}
