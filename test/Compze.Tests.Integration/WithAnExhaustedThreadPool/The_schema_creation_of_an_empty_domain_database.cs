using Compze.Abstractions;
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
using Compze.Threading;
using Compze.Threading.Testing;
using Xunit;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithAnExhaustedThreadPool;

///<summary>A domain database the DbPool has reserved and emptied, which a document db and a tevent store are declared on, and none has<br/>
/// used: the first call to either creates the database's schema, each of its sql layers contributing its tables. Each first call runs<br/>
/// while the thread pool is exhausted (<see cref="ExhaustedThreadPool"/>): a call that finishes needs no pool thread. The pool<br/>
/// leaves the schema to its users, as production does, whose creation of it this specifies.</summary>
[Collection(nameof(ThreadPoolExhaustingSpecifications))]
public class The_schema_creation_of_an_empty_domain_database : UniversalTestBase
{
   const string DomainDatabase = "empty-domain-database";

   ///<summary>Longer than the default of <see cref="ExhaustedThreadPool.Run{TResult}"/>: creating the schema takes seconds<br/>
   /// on a busy database server.</summary>
   static readonly WaitTimeout SchemaCreationTimeout = WaitTimeout.Seconds(30);

   readonly IDependencyInjectionContainer _container;

   public The_schema_creation_of_an_empty_domain_database()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers);
      builder.Registrar.RegisterMatrixComponents(DomainDatabase)
             .TypeIdentifierMapper(registrar => registrar.RequireIntegrationTestTypeMappings())
             .LocalTessagingEngine(_ => {});
      builder.Registrar.DocumentDb();
      builder.Registrar.TeventStore(store => store.Taggregate(dependencies => new CQRS.User(dependencies)));
      _container = builder.Build();
      _container.RootResolver.Resolve<global::Compze.DbPool.IDbPool>().GetDatabase(DomainDatabase).Reserve();
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void a_synchronous_first_unit_of_work_creates_the_schema_and_adds_a_user_to_the_tevent_store() =>
      ExhaustedThreadPool.RunWithTimeoutDump(() => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => CQRS.User.Register(unitOfWork.TaggregateStoreUpdater(), "first@example.com", "password", EntityId.New()).Email),
                                             SchemaCreationTimeout)
                         .Must().Be("first@example.com");

   [PCT] public void a_synchronous_first_unit_of_work_creates_the_schema_and_saves_a_dog_in_the_document_db() =>
      ExhaustedThreadPool.RunWithTimeoutDump(() => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
                                             {
                                                var dog = new Dog { Name = "Fido" };
                                                unitOfWork.DocumentDbUpdater().Save(dog);
                                                return unitOfWork.DocumentDbReader().Get<Dog>(dog.Id).Name;
                                             }),
                                             SchemaCreationTimeout)
                         .Must().Be("Fido");
}
