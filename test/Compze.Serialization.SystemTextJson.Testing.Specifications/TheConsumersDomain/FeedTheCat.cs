using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

///<summary>A tommand an exactly-once endpoint keeps in its outbox until it is delivered, and in its inbox until it is handled.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class FeedTheCat(EntityId cat, string food) : Remotable.ExactlyOnce.Tommand
{
   public EntityId Cat { get; private set; } = cat;
   public string Food { get; private set; } = food;
}

///<summary>A document the document db keeps.</summary>
sealed class CatPhoto(string caption)
{
   public string Caption { get; private set; } = caption;
}
