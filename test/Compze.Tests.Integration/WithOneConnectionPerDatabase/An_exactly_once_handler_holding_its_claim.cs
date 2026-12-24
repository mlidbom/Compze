using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Common.Matrix;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Dog = Compze.Tests.Common.Sql.DocumentDb.Dog;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithOneConnectionPerDatabase;

///<summary>Two exactly-once endpoints of one process joined to one domain database, on a test database pool that gives the database one<br/>
/// pooled connection (<see cref="MatrixDbPoolRegistrations.RegisterSingleConnectionMatrixDbPool"/>), which both endpoints share,<br/>
/// as endpoints of one process joined to one database share its pool. The writer's handler of a <see cref="StoreDogUserAndVocabTommand"/> tommand saves a dog in<br/>
/// its document db, adds a user to its tevent store and a vocab to its memory image state store, stored in the database's tables, and<br/>
/// publishes a <see cref="IWriterTevent.Stored"/>, whose handler in the other endpoint, the sender of the tommand, saves a dog of its own.</summary>
///<remarks>The inbox handles a tessage in one transaction: it claims the tessage, marks it handled, and runs the handler, all of which<br/>
/// commit or roll back as one. So the handler's transaction holds its connection for the handler's whole run. A handling that needed<br/>
/// another connection meanwhile would wait for it until the driver's connection timeout, and fail: under load, with any number of<br/>
/// connections, it waits for one that other handlers hold while they wait the same way.</remarks>
public class An_exactly_once_handler_holding_its_claim : UniversalTestBase
{
   const string DomainDatabase = "exactly-once-endpoints-on-one-connection";
   static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(30);

   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.RegisterSingleConnectionMatrixDbPool()).Build();
   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _writer;
   readonly ExactlyOnceEndpoint _sender;
   readonly StoreDogUserAndVocabTommand _tommand = new(dog: EntityId.New(), user: EntityId.New(), vocab: EntityId.New());
   readonly TaskCompletionSource<EntityId> _reportedDogId = new(TaskCreationOptions.RunContinuationsAsynchronously);
   int _handlingAttempts;
   bool _failFirstAttemptAfterWrites;

   protected An_exactly_once_handler_holding_its_claim()
   {
      _host = MatrixEndpointHost.Create(_root);
      _writer = _host.RegisterEndpoint(new Writer(this), new MemoryImageDomainDatabaseEnvironment(_host.Environment));
      _sender = _host.RegisterEndpoint(new Sender(this), MatrixStoreEndpointHost.CreateNamedDatabaseEnvironment(_host, DomainDatabase));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await _sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(_tommand);
      await _reportedDogId.Task.WaitAsync(NotificationTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      try { await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   ///<summary>The name of the dog, the email of the user and the question of the vocab the writer stored, read in a unit of work of its own.</summary>
   (string DogsName, string UsersEmail, string VocabsQuestion) ReadStoredValues() => _writer.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
   {
      var taggregates = unitOfWork.Resolve<ITaggregateStoreReader>();
      return (unitOfWork.DocumentDbReader().Get<Dog>(_tommand.Dog).Name, taggregates.Get<User>(_tommand.User).Email, taggregates.Get<StoredVocab>(_tommand.Vocab).Question);
   });

   public class whose_tommand_the_other_endpoint_sends : An_exactly_once_handler_holding_its_claim
   {
      [PCT] public void commits_the_dog_the_user_and_the_vocab_it_stores() => ReadStoredValues().Must().Be(("Fido", "kept@example.com", "taberu"));

      [PCT] public async Task publishes_its_tevent_to_the_other_endpoint_whose_handler_holds_a_claim_of_its_own() =>
         (await _reportedDogId.Task).Must().Be(_tommand.Dog);

      [PCT] public void runs_once() => _handlingAttempts.Must().Be(1);
   }

   public class whose_tommand_the_other_endpoint_sends_and_whose_first_handling_attempt_fails_after_storing_them : An_exactly_once_handler_holding_its_claim
   {
      public whose_tommand_the_other_endpoint_sends_and_whose_first_handling_attempt_fails_after_storing_them() => _failFirstAttemptAfterWrites = true;

      [PCT] public void its_second_handling_attempt_commits_the_dog_the_user_and_the_vocab() => ReadStoredValues().Must().Be(("Fido", "kept@example.com", "taberu"));

      [PCT] public void runs_twice() => _handlingAttempts.Must().Be(2);
   }

   void StoreDogUserAndVocab(StoreDogUserAndVocabTommand tommand, IUnitOfWorkResolver unitOfWork)
   {
      var attemptNumber = Interlocked.Increment(ref _handlingAttempts);
      unitOfWork.DocumentDbUpdater().Save(new Dog { Id = tommand.Dog, Name = "Fido" });
      User.Register(unitOfWork.TaggregateStoreUpdater(), "kept@example.com", "password", tommand.User);
      StoredVocab.Create(unitOfWork.TaggregateStoreUpdater(), tommand.Vocab, "taberu");
      unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new StoredTevent(tommand.Dog));
      if(_failFirstAttemptAfterWrites && attemptNumber == 1) throw new InvalidOperationException("The first handling attempt fails after the writes.");
   }

   void HandleStorageNotification(IWriterTevent.Stored stored, IUnitOfWorkResolver unitOfWork)
   {
      unitOfWork.DocumentDbUpdater().Save(new Dog { Name = $"The sender's dog, told of {stored.Dog}" });
      unitOfWork.OnCommittedSuccessfully(() => _reportedDogId.TrySetResult(stored.Dog));
   }

   ///<summary>Stores a dog in the document db, a user in the tevent store and a vocab in the memory image state store, with these ids.</summary>
   public sealed class StoreDogUserAndVocabTommand(EntityId dog, EntityId user, EntityId vocab) : Remotable.ExactlyOnce.Tommand
   {
      public EntityId Dog { get; } = dog;
      public EntityId User { get; } = user;
      public EntityId Vocab { get; } = vocab;
   }

   ///<summary>The writer's storage notifications.</summary>
   public interface IWriterTevent : IExactlyOnceTevent
   {
      ///<summary>The writer stored the dog with the id <see cref="Dog"/>, and the user and the vocab of the same <see cref="StoreDogUserAndVocabTommand"/>.</summary>
      interface Stored : IWriterTevent
      {
         EntityId Dog { get; }
      }
   }

   public sealed class StoredTevent(EntityId dog) : IWriterTevent.Stored
   {
      public TessageId Id { get; } = TessageId.New();
      public EntityId Dog { get; } = dog;
   }

   sealed class Writer(An_exactly_once_handler_holding_its_claim specification) : ExactlyOnceEndpointDeclaration<Writer>, IEndpointIdentity
   {
      readonly An_exactly_once_handler_holding_its_claim _specification = specification;
      public static string Name => "KeeperOnOneConnection";
      public static EndpointId Id { get; } = new(Guid.Parse("4c1f0a52-8e3b-4d27-9b61-07d2e5a8f314"));

      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireIntegrationTestTypeMappings()
                  .DocumentDb()
                  .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                       .StoreInDomainDatabase());

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new User(dependencies)));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle.ForTommand<StoreDogUserAndVocabTommand>(_specification.StoreDogUserAndVocab);
   }

   sealed class Sender(An_exactly_once_handler_holding_its_claim specification) : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      readonly An_exactly_once_handler_holding_its_claim _specification = specification;
      public static string Name => "SenderOnOneConnection";
      public static EndpointId Id { get; } = new(Guid.Parse("b7e94d06-2a5c-4f18-8d3e-91c6f0b2a7d5"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings().DocumentDb();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle.ForTevent<IWriterTevent.Stored>(_specification.HandleStorageNotification);
   }

   ///<summary>The host's <see cref="IEndpointEnvironment"/>, except that the endpoint joins <see cref="DomainDatabase"/>, with the memory image<br/>
   /// state store's tables in it.</summary>
   sealed class MemoryImageDomainDatabaseEnvironment(IEndpointEnvironment hostsEnvironment) : IEndpointEnvironment
   {
      readonly IEndpointEnvironment _hostsEnvironment = hostsEnvironment;

      public void Configure(EndpointBuilder builder) => _hostsEnvironment.Configure(builder);

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => registrar.RegisterMatrixEndpointPersistence(DomainDatabase).RegisterMatrixStoreSqlLayers().RegisterTestMemoryImageSqlLayer());
   }
}
