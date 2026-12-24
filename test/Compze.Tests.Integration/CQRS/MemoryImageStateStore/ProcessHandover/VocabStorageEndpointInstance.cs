using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Clock;
using Compze.Threading;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore.ProcessHandover;

///<summary>An instance of the <see cref="VocabStorageEndpoint"/> endpoint, in a container of its own, cloned from a root whose test database pool every<br/>
/// instance shares: so every instance joins one domain database, and contends for the endpoint's process lock and the store's tables as<br/>
/// processes do. The locks aren't reentrant, so two containers in one process contend for them as two processes would. Its container's<br/>
/// clock is one of its own (<see cref="Clock"/>), which a specification advances past what the instance would otherwise wait out.</summary>
sealed class VocabStorageEndpointInstance : IAsyncDisposable
{
   readonly VocabStorageEndpoint _declaration;
   readonly EntityId _vocabId;

   ///<param name="handoverTimeout">Whether the instance hands over between processes, and how long its start waits for it.</param>
   internal VocabStorageEndpointInstance(IDependencyInjectionContainer root, EntityId vocabId, WaitTimeout? handoverTimeout)
   {
      _vocabId = vocabId;
      _declaration = new VocabStorageEndpoint(vocabId, handoverTimeout, () => HandoverRequestCallback(), Clock);
      Endpoint = _declaration.Build(root.CreateCloneContainerBuilder(), new Environment());
   }

   internal ExactlyOnceEndpoint Endpoint { get; }

   ///<summary>The clock of the instance's container, which follows real time: a specification advances it past the keepalive of a lock, rather<br/>
   /// than wait it out.</summary>
   internal RunningFakeTimeProvider Clock { get; } = new();

   ///<summary>The callback invoked on a handover request. Does nothing by default.</summary>
   internal Action HandoverRequestCallback { get; set; } = () => {};

   ///<inheritdoc cref="VocabStorageEndpoint.QuestionReadWhenClaimed"/>
   internal string? QuestionReadWhenClaimed => _declaration.QuestionReadWhenClaimed;

   ///<inheritdoc cref="VocabStorageEndpoint.MeaningReadWhenClaimed"/>
   internal string? MeaningReadWhenClaimed => _declaration.MeaningReadWhenClaimed;

   ///<summary>Adds the vocab with <paramref name="question"/>, in a unit of work of the endpoint's own.</summary>
   internal void AddVocab(string question) =>
      Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => StoredVocab.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), _vocabId, question));

   ///<summary>Changes the vocab's meaning to <paramref name="meaning"/>, in a unit of work of the endpoint's own, which runs<br/>
   /// <paramref name="onPrepare"/> as its transaction prepares to commit: while the store's write is under way.</summary>
   internal void ChangeMeaning(string meaning, Action onPrepare) =>
      Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(_vocabId).ChangeMeaning(meaning);
         new VolatileLambdaTransactionParticipant(onPrepare: onPrepare).EnsureEnlistedInAnyAmbientTransaction();
      });

   public async ValueTask DisposeAsync()
   {
      try
      {
         await Endpoint.DisposeAsync();
      }
      finally
      {
         Clock.Dispose();
      }
   }

   ///<summary>The current test's transport and serializer, and its persistence layer's domain database, named for the endpoint, with the<br/>
   /// memory image state store's tables in it.</summary>
   sealed class Environment : IEndpointEnvironment
   {
      public void Configure(EndpointBuilder builder) => builder.ConfigureTransport(registrar => registrar.RegisterMatrixEndpointTransport());

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => registrar.RegisterMatrixEndpointPersistence(builder.Configuration.Id.ToString()).RegisterTestMemoryImageSqlLayer());
   }
}
