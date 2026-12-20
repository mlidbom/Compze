using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;
using Compze.TypeIdentifiers;
using Compze.Internals.TypeIdentifiers.Interning;
using static Compze.Must.MustActions;
using Dog = Compze.Tests.Common.Sql.DocumentDb.Dog;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithOneConnectionPerDatabase;

///<summary>The type-id interner of a domain database that a document db keeps dogs in, on a test database pool that gives the database one<br/>
/// pooled connection (<see cref="MatrixDbPoolRegistrations.CurrentTestsDbPoolWithOneConnectionPerDatabase"/>). The interner reads and<br/>
/// writes outside any unit of work's transaction, through a pool of its own on the database, never the database's pool that units of work<br/>
/// hold their transactions' connections from. So it interns a type whatever connections units of work hold, from inside a unit of work<br/>
/// too, and what it interns is committed whatever that unit of work does.</summary>
///<remarks>A type is interned as it is first stored: inside a unit of work, which may hold a lock that other units of work wait for, each<br/>
/// holding its connection. From their pool, the interning would wait for a connection only they can give back.</remarks>
public class The_interner : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container = TheContainer();

   static IDependencyInjectionContainer TheContainer()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()
             .RequireIntegrationTestTypeMappings()
             .CurrentTestsStandaloneStorage("the-interner-of-a-document-db")
             .DocumentDb();
      return builder.Build();
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   ///<summary>The type id of a type that nothing has stored in the database: the type of a user's registration, which only a tevent store stores.</summary>
   TypeId TheTypeNewToTheDatabase => _container.RootResolver.Resolve<ITypeMap>().GetId(typeof(UserRegistered));

   ITypeIdInterner TheInterner => _container.RootResolver.Resolve<ITypeIdInterner>();

   ///<summary>The type the database knows <paramref name="internedId"/> as, read by an interner that has read nothing before, as at the<br/>
   /// application's next start.</summary>
   TypeId TheTypeTheDatabaseKnowsAs(int internedId) =>
      TypeIdInterner.For(_container.RootResolver.Resolve<ITypeIdInternerPersistence>(), _container.RootResolver.Resolve<ITypeMap>()).GetTypeId(internedId);

   ///<summary>Saves a new dog: the unit of work's transaction reads and writes the document db's table on the database's only connection,<br/>
   /// which it then holds until it completes.</summary>
   static void HoldTheDatabasesOnlyConnection(IUnitOfWorkResolver unitOfWork) => unitOfWork.DocumentDbUpdater().Save(new Dog());

   [PCT] public void inside_a_unit_of_work_that_holds_the_databases_only_connection_it_interns_a_type_new_to_the_database()
   {
      var internedId = _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         HoldTheDatabasesOnlyConnection(unitOfWork);
         return TheInterner.GetOrInternId(TheTypeNewToTheDatabase);
      });
      TheTypeTheDatabaseKnowsAs(internedId).Must().Be(TheTypeNewToTheDatabase);
   }

   [PCT] public void a_type_it_interned_inside_a_unit_of_work_that_then_rolled_back_stays_interned()
   {
      int? internedId = null;
      Invoking(() => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         HoldTheDatabasesOnlyConnection(unitOfWork);
         internedId = TheInterner.GetOrInternId(TheTypeNewToTheDatabase);
         throw new RollBackTheUnitOfWorkException();
      })).Must().Throw<RollBackTheUnitOfWorkException>();
      TheTypeTheDatabaseKnowsAs(internedId!.Value).Must().Be(TheTypeNewToTheDatabase);
   }

   [PCT] public async Task while_a_unit_of_work_on_another_thread_holds_the_databases_only_connection_it_interns_a_type_new_to_the_database()
   {
      var completionOfTheHoldingUnitOfWork = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
      var holdingUnitOfWork = Task.RunOnDedicatedThreadAsync(() => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         HoldTheDatabasesOnlyConnection(unitOfWork);
         completionOfTheHoldingUnitOfWork.AwaitPassThrough();
      }));
      await completionOfTheHoldingUnitOfWork.AwaitQueueLengthEqualToAsync(1);

      int internedId;
      try
      {
         internedId = TheInterner.GetOrInternId(TheTypeNewToTheDatabase);
      }
      finally
      {
         completionOfTheHoldingUnitOfWork.Open();
      }

      await holdingUnitOfWork;
      TheTypeTheDatabaseKnowsAs(internedId).Must().Be(TheTypeNewToTheDatabase);
   }

   sealed class RollBackTheUnitOfWorkException : Exception;
}
