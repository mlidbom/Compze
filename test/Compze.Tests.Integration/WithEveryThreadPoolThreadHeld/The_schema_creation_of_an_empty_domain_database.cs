using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers.DependencyInjection;
using Xunit;
using static Compze.Hosting.Testing.Wiring.DummyConfigurationParameterProviderRegistrar;
using Compze.Sql.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>A domain database the DbPool has reserved and emptied, which a document db and a tevent store are declared on, and none has<br/>
/// used: the first call to either creates the database's schema, each of its sql layers contributing its tables. Each first call runs<br/>
/// while every thread-pool thread is held (<see cref="EveryThreadPoolThreadHeld"/>): a call that finishes needs no pool thread. The pool<br/>
/// leaves the schema to its users, as production does, whose creation of it this specifies.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class The_schema_creation_of_an_empty_domain_database : UniversalTestBase
{
   const string DomainDatabase = "empty-domain-database";

   ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: creating the schema takes seconds<br/>
   /// on a busy database server.</summary>
   static readonly TimeSpan PatienceForCreatingTheSchema = TimeSpan.FromSeconds(30);

   readonly IDependencyInjectionContainer _container;

   public The_schema_creation_of_an_empty_domain_database()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers);
      builder.Registrar.CurrentTestsPluggableComponents(DomainDatabase)
             .TypeIdentifierMapper(registrar => registrar.RequireIntegrationTestTypeMappings())
             .DummyConfigurationParameterProvider()
             .LocalTessagingEngine(_ => {});
      builder.Registrar.DocumentDb();
      builder.Registrar.TeventStore(store => store.Taggregate(dependencies => new CQRS.User(dependencies)));
      _container = builder.Build();
      _container.Resolve<global::Compze.DbPool.IDbPool>().DatabaseFor(DomainDatabase).Reserve();
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   [PCT] public void a_synchronous_first_unit_of_work_creates_the_schema_and_adds_a_user_to_the_tevent_store() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteUnitOfWork(unitOfWork => CQRS.User.Register(unitOfWork.TaggregateStoreUpdater(), "first@example.com", "password", EntityId.New()).Email),
                                    PatienceForCreatingTheSchema)
                               .Must().Be("first@example.com");

   [PCT] public void a_synchronous_first_unit_of_work_creates_the_schema_and_saves_a_dog_in_the_document_db() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteUnitOfWork(unitOfWork =>
                                    {
                                       var dog = new Dog { Name = "Fido" };
                                       unitOfWork.DocumentDbUpdater().Save(dog);
                                       return unitOfWork.DocumentDbReader().Get<Dog>(dog.Id).Name;
                                    }),
                                    PatienceForCreatingTheSchema)
                               .Must().Be("Fido");
}
