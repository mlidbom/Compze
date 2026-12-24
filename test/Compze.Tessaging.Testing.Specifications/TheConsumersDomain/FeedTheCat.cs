using Compze.Abstractions;
using Compze.SerializedData;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Tessaging.Testing.Specifications.TheConsumersDomain;

///<summary>A tommand an exactly-once endpoint stores in its outbox until it is delivered, and in its inbox until it is handled. Its<br/>
/// <see cref="Food"/> was stored as <c>Meal</c> before version 2 of the assembly's serialized data.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class FeedTheCat(EntityId cat, string food, Option<string> bowl) : Remotable.ExactlyOnce.Tommand
{
   public EntityId Cat { get; private set; } = cat;
   [RenamedFrom("Meal", version: 2)] public string Food { get; private set; } = food;
   public Option<string> Bowl { get; private set; } = bowl;
}
