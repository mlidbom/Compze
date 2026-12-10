using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Threading;

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An exactly-once endpoint whose container keeps vocabs in a memory image state store in the endpoint's domain database. The store<br/>
/// waits for no other memory image to release its tables, so its first load fails at once while another holds them. That first load runs<br/>
/// once the endpoint is claimed, reading the vocab with the id the declaration is given, and the declaration records the question it read.<br/>
/// It hands over between processes if it is given how long to wait for that.</summary>
sealed class VocabKeeper : ExactlyOnceEndpointDeclaration<VocabKeeper>, IEndpointIdentity
{
   readonly EntityId _vocabId;
   readonly WaitTimeout? _handOverWaitingAtMost;

   internal VocabKeeper(EntityId vocabId, WaitTimeout? handOverWaitingAtMost)
   {
      _vocabId = vocabId;
      _handOverWaitingAtMost = handOverWaitingAtMost;
   }

   public static string Name => nameof(VocabKeeper);
   public static EndpointId Id { get; } = new(Guid.Parse("5B0E7C2A-93D4-4E1F-8A6B-2C7D9F31E480"));

   ///<summary>The question of the vocab the store's first load read once the endpoint was claimed: null until then, and when the store held no<br/>
   /// such vocab.</summary>
   internal string? QuestionReadOnceClaimed { get; private set; }

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.RequireIntegrationTestTypeMappings()
               .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                     .StoredInTheDomainDatabase(rows => rows.ClassNamed<StoredVocab>("vocab")));

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
   {
      if(_handOverWaitingAtMost is {} waitingAtMost) endpoint.HandsOverBetweenProcesses(waitingAtMost);
      endpoint.OnceClaimed((resolver, _) =>
      {
         QuestionReadOnceClaimed = resolver.Resolve<ITaggregateStoreReader>().TryGet<StoredVocab>(_vocabId, out var vocab) ? vocab.Question : null;
         return Task.CompletedTask;
      });
   }
}
