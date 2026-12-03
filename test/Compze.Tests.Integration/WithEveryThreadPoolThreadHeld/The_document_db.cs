using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>A document db holding a dog, in a domain database that a tevent store holding a user shares: the document db's synchronous<br/>
/// reads and writes, each run while every thread-pool thread is held (<see cref="EveryThreadPoolThreadHeld"/>). A call that finishes<br/>
/// needs no pool thread. One that waits for one stalls whenever the pool is busy, as it is under load.</summary>
///<remarks>On Linux, .NET emulates a synchronous call on a socket that anything has used asynchronously. The document db has no<br/>
/// asynchronous calls, but the stores beside it in its domain database do, such as the tevent store's: an asynchronous unit of work<br/>
/// returns the connection it used to the provider's pool, and the document db's next call gets it. So each operation runs both on<br/>
/// connections only synchronous calls have used and on one an asynchronous unit of work has used.</remarks>
public class The_document_db : UniversalTestBase
{
   const string NameOfANewDog = "Rex";
   const string NewNameOfTheDog = "Fido the second";

   readonly IDependencyInjectionContainer _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                                                                    declareTeventStoreTaggregates: store => store.Taggregate<CQRS.User>());
   readonly Dog _dog = new() { Name = "Fido" };
   readonly EntityId _userId = EntityId.New();

   protected The_document_db() => _container.ExecuteUnitOfWork(unitOfWork =>
   {
      unitOfWork.DocumentDbUpdater().Save(_dog);
      CQRS.User.Register(unitOfWork.TaggregateStoreUpdater(), "registered@example.com", "password", _userId);
   });

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   ///<summary>Runs <paramref name="call"/> with every thread-pool thread held, unless the context skips it: see<br/>
   /// <see cref="SkipWhereTheLinuxSocketRaceCanStallIt"/>.</summary>
   TResult RunWithEveryThreadPoolThreadHeld<TResult>(Func<TResult> call)
   {
      SkipWhereTheLinuxSocketRaceCanStallIt();
      return EveryThreadPoolThreadHeld.Run(call);
   }

   ///<summary>Skips the current specification where <see cref="TheLinuxSocketRace"/> can stall it: where an asynchronous unit of<br/>
   /// work has used the connection, on Linux.</summary>
   protected virtual void SkipWhereTheLinuxSocketRaceCanStallIt() {}

   string NameOfTheDogASynchronousReadGets() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<Dog>(_dog.Id).Name));

   IReadOnlyList<string> NamesOfTheDogsASynchronousBulkReadGets() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAll<Dog>().Select(it => it.Name).ToList()));

   IReadOnlyList<string> NamesOfTheDogsASynchronousReadOfTheirIdsGets() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().GetAll<Dog>([_dog.Id]).Select(it => it.Name).ToList()));

   string NameOfTheNewDogASynchronousUnitOfWorkSavesAndGets() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteUnitOfWork(unitOfWork =>
      {
         var newDog = new Dog { Name = NameOfANewDog };
         unitOfWork.DocumentDbUpdater().Save(newDog);
         return unitOfWork.DocumentDbReader().Get<Dog>(newDog.Id).Name;
      }));

   string NameOfTheDogASynchronousUnitOfWorkGetsForUpdateAndChanges() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteUnitOfWork(unitOfWork =>
      {
         var dog = unitOfWork.DocumentDbUpdater().GetForUpdate<Dog>(_dog.Id);
         dog.Name = NewNameOfTheDog;
         return dog.Name;
      }));

   IReadOnlyList<Guid> IdsOfTheDogsAfterASynchronousUnitOfWorkDeletesTheDog() =>
      RunWithEveryThreadPoolThreadHeld(() =>
      {
         _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.DocumentDbUpdater().Delete<Dog>(_dog.Id));
         return _container.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAllIds<Dog>().ToList());
      });

   ///<summary>Every call to the database so far was synchronous: the dog's save and the user's registration.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class on_connections_only_synchronous_calls_have_used : The_document_db
   {
      [PCT] public void a_synchronous_read_gets_the_dog() => NameOfTheDogASynchronousReadGets().Must().Be("Fido");
      [PCT] public void a_synchronous_bulk_read_gets_the_dog() => NamesOfTheDogsASynchronousBulkReadGets().Must().Contain("Fido");
      [PCT] public void a_synchronous_read_of_the_dogs_with_given_ids_gets_the_dog() => NamesOfTheDogsASynchronousReadOfTheirIdsGets().Must().SequenceEqual(["Fido"]);
      [PCT] public void a_synchronous_unit_of_work_saves_a_new_dog_and_gets_it() => NameOfTheNewDogASynchronousUnitOfWorkSavesAndGets().Must().Be(NameOfANewDog);
      [PCT] public void a_synchronous_unit_of_work_gets_the_dog_for_update_and_changes_its_name() => NameOfTheDogASynchronousUnitOfWorkGetsForUpdateAndChanges().Must().Be(NewNameOfTheDog);
      [PCT] public void a_synchronous_unit_of_work_deletes_the_dog() => IdsOfTheDogsAfterASynchronousUnitOfWorkDeletesTheDog().Must().BeEmpty();
   }

   ///<summary>After the dog's save and the user's registration, an asynchronous unit of work got the user for update from the tevent<br/>
   /// store, reading its history asynchronously on the connection of its transaction, and changed its email.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class on_a_connection_an_asynchronous_unit_of_work_has_used : The_document_db
   {
      protected override void SkipWhereTheLinuxSocketRaceCanStallIt() => TheLinuxSocketRace.SkipOnLinuxWhenTheDatabaseIsAServer();

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
            (await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<CQRS.User>(_userId)).ChangeEmail("changed-asynchronously@example.com"));
      }

      [PCT] public void a_synchronous_read_gets_the_dog() => NameOfTheDogASynchronousReadGets().Must().Be("Fido");
      [PCT] public void a_synchronous_bulk_read_gets_the_dog() => NamesOfTheDogsASynchronousBulkReadGets().Must().Contain("Fido");
      [PCT] public void a_synchronous_read_of_the_dogs_with_given_ids_gets_the_dog() => NamesOfTheDogsASynchronousReadOfTheirIdsGets().Must().SequenceEqual(["Fido"]);
      [PCT] public void a_synchronous_unit_of_work_saves_a_new_dog_and_gets_it() => NameOfTheNewDogASynchronousUnitOfWorkSavesAndGets().Must().Be(NameOfANewDog);
      [PCT] public void a_synchronous_unit_of_work_gets_the_dog_for_update_and_changes_its_name() => NameOfTheDogASynchronousUnitOfWorkGetsForUpdateAndChanges().Must().Be(NewNameOfTheDog);
      [PCT] public void a_synchronous_unit_of_work_deletes_the_dog() => IdsOfTheDogsAfterASynchronousUnitOfWorkDeletesTheDog().Must().BeEmpty();
   }
}
