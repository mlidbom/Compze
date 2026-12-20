namespace Compze.Tessaging.TessageBus._internal.AtLeastOnce;

///<summary>What an endpoint's store records of who may run its at-least-once tommands: the store's own id, and the runner<br/>
/// generation that is open, if any, with the lock domain and the machine it was opened in. One per endpoint, for as long as the<br/>
/// endpoint exists.</summary>
sealed class TommandRunnerOwnershipState(Guid storeId, Guid? lockDomainId, Guid? generation, string? location, string? machineId)
{
   ///<summary>Identifies the endpoint's store, made when the endpoint first opens its tommand runner: part of the name of the runner<br/>
   /// lock on the machine, so that two stores of one endpoint never share it.</summary>
   internal Guid StoreId { get; } = storeId;

   ///<summary>The lock domain the open generation, or the last one, was opened in.</summary>
   internal Guid? LockDomainId { get; } = lockDomainId;

   ///<summary>The open generation: null once its runner has closed it.</summary>
   internal Guid? Generation { get; } = generation;

   ///<summary>Where the process that opened the generation ran, for people: the machine's name, and the user's.</summary>
   internal string? Location { get; } = location;

   ///<summary>The id the operating system gives the machine the generation was opened on, where it gives one.</summary>
   internal string? MachineId { get; } = machineId;

   internal static TommandRunnerOwnershipState Create() => new(Guid.NewGuid(), null, null, null, null);

   internal bool IsFrom(Guid lockDomainId, string? machineId) => LockDomainId == lockDomainId && MachineId == machineId;

   ///<summary>True if a generation is open, from <paramref name="lockDomainId"/> on <paramref name="machineId"/>: false for no domain.</summary>
   internal bool IsOpenIn(Guid? lockDomainId, string? machineId) => Generation != null && lockDomainId is {} domain && IsFrom(domain, machineId);

   internal TommandRunnerOwnershipState WithOpenGeneration(Guid lockDomainId, string? machineId, Guid generation) =>
      new(StoreId, lockDomainId, generation, $"{Environment.MachineName} ({Environment.UserName})", machineId);

   internal TommandRunnerOwnershipState WithClosedGeneration() => new(StoreId, LockDomainId, null, Location, MachineId);
}
