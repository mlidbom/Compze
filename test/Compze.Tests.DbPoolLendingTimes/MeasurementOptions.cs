namespace Compze.Tests.DbPoolLendingTimes;

///<summary>How much lending <see cref="LendingMeasurements"/> measures.</summary>
sealed class MeasurementOptions
{
   ///<summary>How many pools reserve one database each, one after another, and how many databases one pool reserves.</summary>
   internal int Rounds { get; set; } = 30;

   ///<summary>How many pools reserve databases at once, in the measurement of lending under contention.</summary>
   internal int ConcurrentPools { get; set; } = 16;

   ///<summary>How long the pools of the measurement of lending under contention go on.</summary>
   internal TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(30);

   ///<summary>The DbPool service the pools reserve from, as <c>host:port</c>, or null for the one the program's build names.</summary>
   internal string? DbPoolService { get; set; }
}
