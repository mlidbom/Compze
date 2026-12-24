using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Tessaging.Testing.Specifications.TheConsumersDomain;

interface ICatFed : IExactlyOnceTevent;

///<summary>A tevent an endpoint stores in its outbox until every subscriber has received it, and a subscriber in its inbox until it is handled.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class CatFed(string food) : ICatFed
{
   public TessageId Id { get; private set; } = TessageId.New();
   public string Food { get; private set; } = food;
}

///<summary>The wrapper of a publisher that has one of its own.</summary>
interface IFeedingAppTevent<out T> : IPublisherTevent<T> where T : IExactlyOnceTevent;

sealed class FeedingAppTevent<T>(T tevent) : PublisherTevent<T>(tevent), IFeedingAppTevent<T> where T : IExactlyOnceTevent;
