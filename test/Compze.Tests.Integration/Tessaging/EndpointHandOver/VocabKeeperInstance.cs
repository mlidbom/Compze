using System.Diagnostics;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Teventive.MemoryImageStateStore.MicrosoftSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.MySql.Wiring;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Threading;

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An instance of the <see cref="VocabKeeper"/> endpoint, in a container of its own, cloned from a root whose test database pool every<br/>
/// instance shares: so every instance joins one domain database, and contends for the endpoint's process lock and the store's tables as<br/>
/// processes do. The locks aren't reentrant, so two containers in one process contend for them as two processes would.</summary>
sealed class VocabKeeperInstance : IAsyncDisposable
{
   readonly VocabKeeper _declaration;

   internal VocabKeeperInstance(IDependencyInjectionContainer root, EntityId vocabId, WaitTimeout? handOverWaitingAtMost)
   {
      _declaration = new VocabKeeper(vocabId, handOverWaitingAtMost);
      Endpoint = _declaration.Build(root.CreateCloneContainerBuilder(), new Environment());
   }

   internal ExactlyOnceEndpoint Endpoint { get; }

   ///<inheritdoc cref="VocabKeeper.QuestionReadOnceClaimed"/>
   internal string? QuestionReadOnceClaimed => _declaration.QuestionReadOnceClaimed;

   ///<summary>Adds a vocab with <paramref name="vocabId"/> and <paramref name="question"/>, in a unit of work of the endpoint's own.</summary>
   internal void AddAVocab(EntityId vocabId, string question) =>
      Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => StoredVocab.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), vocabId, question));

   public ValueTask DisposeAsync() => Endpoint.DisposeAsync();

   ///<summary>The current test's transport and serializer, and its persistence layer's domain database, named for the endpoint, with the<br/>
   /// memory image state store's tables in it.</summary>
   sealed class Environment : IEndpointEnvironment
   {
      public void Configure(EndpointBuilder builder)
      {
         builder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         builder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => TheMemoryImageStateStoresSqlLayer(registrar.CurrentTestsEndpointPersistence(builder.Configuration.Id.ToString())));

      static IComponentRegistrar TheMemoryImageStateStoresSqlLayer(IComponentRegistrar registrar) => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => registrar.MsSqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.MySql => registrar.MySqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.PgSql => registrar.PgSqlMemoryImageStateStoreSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
   }
}
