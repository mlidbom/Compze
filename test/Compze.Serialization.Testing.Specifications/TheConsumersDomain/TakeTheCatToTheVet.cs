using Compze.Abstractions;
using Compze.SerializedData;
using JetBrains.Annotations;

namespace Compze.Serialization.Testing.Specifications.TheConsumersDomain;

///<summary>A chore that had an <c>Urgency</c> before version 2 of the assembly's serialized data.</summary>
[RemovedMember("Urgency", version: 2), UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class TakeTheCatToTheVet(EntityId cat, string complaint) : IChore
{
   public EntityId Cat { get; private set; } = cat;
   public string Complaint { get; private set; } = complaint;
}
