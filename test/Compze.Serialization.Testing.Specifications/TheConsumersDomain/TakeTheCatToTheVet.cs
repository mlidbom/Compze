using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Serialization.Testing.Specifications.TheConsumersDomain;

///<summary>An at-least-once tommand, whose handler acts outside the domain database. An endpoint stores it as it stores an exactly-once<br/>
/// one: in its outbox until it is delivered, and in its inbox until it is handled.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class TakeTheCatToTheVet(EntityId cat, string complaint) : IAtLeastOnceTommand
{
   public TessageId Id { get; private set; } = TessageId.New();
   public EntityId Cat { get; private set; } = cat;
   public string Complaint { get; private set; } = complaint;
}
