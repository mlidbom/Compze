using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Threading;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore.ProcessHandover;

///<summary>An exactly-once endpoint that stores vocabs in a memory image state store in its domain database, and loads the store when claimed,<br/>
/// before it listens. An optional handover request callback runs before shutdown.</summary>
sealed class VocabStorageEndpoint : ExactlyOnceEndpointDeclaration<VocabStorageEndpoint>, IEndpointIdentity
{
   readonly EntityId _vocabId;
   readonly WaitTimeout? _handoverTimeout;
   readonly Action _handoverRequestCallback;
   readonly TimeProvider _clock;

   internal VocabStorageEndpoint(EntityId vocabId, WaitTimeout? handoverTimeout, Action handoverRequestCallback, TimeProvider clock)
   {
      _vocabId = vocabId;
      _handoverTimeout = handoverTimeout;
      _handoverRequestCallback = handoverRequestCallback;
      _clock = clock;
   }

   public static string Name => nameof(VocabStorageEndpoint);
   public static EndpointId Id { get; } = new(Guid.Parse("5B0E7C2A-93D4-4E1F-8A6B-2C7D9F31E480"));

   ///<summary>The question of the vocab the store's first load read once the endpoint was claimed: null until then, and when the store held no<br/>
   /// such vocab.</summary>
   internal string? QuestionReadWhenClaimed { get; private set; }

   ///<summary>The meaning of the vocab the store's first load read once the endpoint was claimed, as <see cref="QuestionReadWhenClaimed"/>.</summary>
   internal string? MeaningReadWhenClaimed { get; private set; }

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.RequireIntegrationTestTypeMappings()
               .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                     .StoreInDomainDatabase());

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
   {
      endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      if(_handoverTimeout is {} handoverTimeout)
      {
         endpoint.EnableProcessHandover(handoverTimeout);
         endpoint.OnHandoverRequested((_, _) =>
         {
            _handoverRequestCallback();
            return Task.CompletedTask;
         });
      }

      endpoint.OnClaimed((resolver, _) =>
      {
         if(resolver.Resolve<ITaggregateStoreReader>().TryGet<StoredVocab>(_vocabId, out var vocab))
         {
            QuestionReadWhenClaimed = vocab.Question;
            MeaningReadWhenClaimed = vocab.Meaning;
         }

         return Task.CompletedTask;
      });
   }
}
