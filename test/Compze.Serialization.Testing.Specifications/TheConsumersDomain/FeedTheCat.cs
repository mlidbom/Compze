using Compze.Abstractions;
using Compze.SerializedData;
using JetBrains.Annotations;

namespace Compze.Serialization.Testing.Specifications.TheConsumersDomain;

///<summary>A chore whose <see cref="Food"/> was stored as <c>Meal</c> before version 2 of the assembly's serialized data.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class FeedTheCat(EntityId cat, string? food) : IChore
{
   public EntityId Cat { get; private set; } = cat;
   [RenamedFrom("Meal", version: 2)] public string? Food { get; private set; } = food;
}
