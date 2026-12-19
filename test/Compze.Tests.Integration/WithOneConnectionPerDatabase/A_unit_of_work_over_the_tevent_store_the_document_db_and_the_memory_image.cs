using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using static Compze.Must.MustActions;
using Dog = Compze.Tests.Common.Sql.DocumentDb.Dog;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithOneConnectionPerDatabase;

///<summary>An application whose domain database holds a tevent store keeping users, a document db and a memory image state store keeping<br/>
/// vocabs in its tables, on a test database pool that gives the database one pooled connection<br/>
/// (<see cref="MatrixDbPoolRegistrations.CurrentTestsDbPoolWithOneConnectionPerDatabase"/>), and leaves its schema to the stores, as<br/>
/// production does. Each start of the application is a container of its own on the database, one after the other.</summary>
///<remarks>A unit of work holds its transaction's connection until it completes. One that needed another connection meanwhile would wait<br/>
/// for it until the driver's connection timeout, and fail: under load, with any number of connections, it waits for a connection that<br/>
/// other units of work hold while they wait for it. So each unit of work here completing shows that the stores use one connection at a<br/>
/// time, its transaction's.</remarks>
public class A_unit_of_work_over_the_tevent_store_the_document_db_and_the_memory_image : UniversalTestBase
{
   const string DomainDatabase = "the-tevent-store-the-document-db-and-the-memory-image";

   ///<summary>The container each start of the application is a clone of: clones share its database of the test database pool. It never uses<br/>
   /// the stores itself.</summary>
   readonly IDependencyInjectionContainer _composition = TheComposition();

   IDependencyInjectionContainer? _theApplication;

   readonly EntityId _userId = EntityId.New();
   readonly Dog _dog = new() { Name = "Fido" };
   readonly EntityId _vocabId = new(Guid.NewGuid());

   ///<summary>The start of the application started last, starting one if none is.</summary>
   IDependencyInjectionContainer TheApplication => _theApplication ??= _composition.CloneAndBuild();

   ///<summary>Disposes the start of the application started last, as its process does as it ends, and starts the next on the database: its<br/>
   /// memory image hasn't loaded yet.</summary>
   async Task StartTheApplicationAgainAsync()
   {
      if(_theApplication != null) await _theApplication.StopTheEngineAndDisposeAsync();
      _theApplication = _composition.CloneAndBuild();
   }

   static IDependencyInjectionContainer TheComposition()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Scoped.For<AsyncOnly>().CreatedBy(() => new AsyncOnly()));
      builder.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()
             .RequireIntegrationTestTypeMappings()
             .CurrentTestsStandaloneStorage(DomainDatabase)
             .CurrentTestsMemoryImageStateStoresSqlLayer()
             .DocumentDb()
             .TeventStore(store => store.Taggregate(dependencies => new User(dependencies)))
             .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                  .StoredInTheDomainDatabase(rows => rows.ClassNamed<StoredVocab>("vocab")))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_theApplication != null) await _theApplication.StopTheEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   sealed class AsyncOnly : IAsyncDisposable
   {
      public ValueTask DisposeAsync() => ValueTask.CompletedTask;
   }

   void InAUnitOfWork(Action<IUnitOfWorkResolver> work) => TheApplication.ScopeFactory.ExecuteUnitOfWork(work);

   Task InAnAsynchronousUnitOfWork(Func<IUnitOfWorkResolver, Task> work) => TheApplication.ScopeFactory.ExecuteUnitOfWorkAsync(work);

   void SaveTheDogAddTheUserAndAddTheVocab(IUnitOfWorkResolver unitOfWork)
   {
      unitOfWork.DocumentDbUpdater().Save(_dog);
      User.Register(unitOfWork.TaggregateStoreUpdater(), "registered@example.com", "password", _userId);
      StoredVocab.Create(unitOfWork.TaggregateStoreUpdater(), _vocabId, "taberu");
   }

   ///<summary>The dog's name, the user's email and the vocab's meaning, as the stores hold them once the unit of work has completed: null for<br/>
   /// each the stores don't hold.</summary>
   (string? DogsName, string? UsersEmail, string? VocabsMeaning) WhatTheStoresHold() => TheApplication.ExecuteInIsolatedScope(scope =>
   {
      var taggregates = scope.Resolve<ITaggregateStoreReader>();
      return (scope.DocumentDbReader().TryGet<Dog>(_dog.Id, out var dog) ? dog.Name : null,
              taggregates.TryGet<User>(_userId, out var user) ? user.Email : null,
              taggregates.TryGet<StoredVocab>(_vocabId, out var vocab) ? vocab.Meaning : null);
   });

   ///<summary>Nothing has used the domain database: the unit of work's stores create their tables as they first use them, and the memory<br/>
   /// image loads, finding nothing, at the unit of work's first use of it, after the document db has saved the dog in the unit of work's<br/>
   /// transaction.</summary>
   public class on_an_empty_domain_database : A_unit_of_work_over_the_tevent_store_the_document_db_and_the_memory_image
   {
      [PCT] public void refusing_synchronous_disposal_rolls_back_the_dog_the_user_and_the_vocab()
      {
         Invoking(() => InAUnitOfWork(unitOfWork =>
         {
            SaveTheDogAddTheUserAndAddTheVocab(unitOfWork);
            unitOfWork.Resolve<AsyncOnly>();
         })).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(AsyncOnly));

         WhatTheStoresHold().Must().Be(((string?)null, (string?)null, (string?)null));
      }

      [PCT] public void a_synchronous_one_saves_a_dog_adds_a_user_and_adds_a_vocab()
      {
         InAUnitOfWork(SaveTheDogAddTheUserAndAddTheVocab);
         WhatTheStoresHold().Must().Be(("Fido", "registered@example.com", ""));
      }

      [PCT] public async Task an_asynchronous_one_saves_a_dog_adds_a_user_and_adds_a_vocab()
      {
         await InAnAsynchronousUnitOfWork(unitOfWork =>
         {
            SaveTheDogAddTheUserAndAddTheVocab(unitOfWork);
            return Task.CompletedTask;
         });
         WhatTheStoresHold().Must().Be(("Fido", "registered@example.com", ""));
      }
   }

   ///<summary>A unit of work of the application's first start has saved the dog, added the user and added the vocab.</summary>
   public class holding_a_dog_a_user_and_a_vocab : A_unit_of_work_over_the_tevent_store_the_document_db_and_the_memory_image
   {
      public holding_a_dog_a_user_and_a_vocab() => InAUnitOfWork(SaveTheDogAddTheUserAndAddTheVocab);

      void GetEachForUpdateAndChangeIt(IUnitOfWorkResolver unitOfWork)
      {
         unitOfWork.DocumentDbUpdater().GetForUpdate<Dog>(_dog.Id).Name = "Fido the second";
         unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId).ChangeEmail("changed@example.com");
         unitOfWork.TaggregateStoreUpdater().GetForUpdate<StoredVocab>(_vocabId).ChangeMeaning("to eat");
      }

      async Task GetEachForUpdateAsynchronouslyAndChangeIt(IUnitOfWorkResolver unitOfWork)
      {
         unitOfWork.DocumentDbUpdater().GetForUpdate<Dog>(_dog.Id).Name = "Fido the second";
         (await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<User>(_userId)).ChangeEmail("changed@example.com");
         (await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<StoredVocab>(_vocabId)).ChangeMeaning("to eat");
      }

      ///<summary>The start that added them: its memory image has loaded.</summary>
      public class in_the_start_of_the_application_that_added_them : holding_a_dog_a_user_and_a_vocab
      {
         [PCT] public void a_synchronous_one_gets_each_for_update_and_changes_it()
         {
            InAUnitOfWork(GetEachForUpdateAndChangeIt);
            WhatTheStoresHold().Must().Be(("Fido the second", "changed@example.com", "to eat"));
         }

         [PCT] public async Task an_asynchronous_one_gets_each_for_update_and_changes_it()
         {
            await InAnAsynchronousUnitOfWork(GetEachForUpdateAsynchronouslyAndChangeIt);
            WhatTheStoresHold().Must().Be(("Fido the second", "changed@example.com", "to eat"));
         }

         [PCT] public void a_synchronous_one_deletes_each()
         {
            InAUnitOfWork(unitOfWork =>
            {
               unitOfWork.DocumentDbUpdater().Delete<Dog>(_dog.Id);
               unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId).Delete();
               unitOfWork.TaggregateStoreUpdater().GetForUpdate<StoredVocab>(_vocabId).Delete();
            });
            WhatTheStoresHold().Must().Be(((string?)null, (string?)null, (string?)null));
         }
      }

      ///<summary>The next start of the application: its memory image loads at the unit of work's first use of it, after the document db has<br/>
      /// read the dog in the unit of work's transaction.</summary>
      public class in_the_next_start_of_the_application : holding_a_dog_a_user_and_a_vocab
      {
         protected override Task InitializeAsyncInternal() => StartTheApplicationAgainAsync();

         [PCT] public void a_synchronous_one_gets_each_for_update_and_changes_it()
         {
            InAUnitOfWork(GetEachForUpdateAndChangeIt);
            WhatTheStoresHold().Must().Be(("Fido the second", "changed@example.com", "to eat"));
         }

         [PCT] public async Task an_asynchronous_one_gets_each_for_update_and_changes_it()
         {
            await InAnAsynchronousUnitOfWork(GetEachForUpdateAsynchronouslyAndChangeIt);
            WhatTheStoresHold().Must().Be(("Fido the second", "changed@example.com", "to eat"));
         }
      }

      ///<summary>Another start of the application, while the start that added them still runs, holding the memory image's tables: the other<br/>
      /// start's memory image is refused them at its first load, at the unit of work's first use of it, after the document db has read the<br/>
      /// dog in the unit of work's transaction.</summary>
      public class in_another_start_of_the_application_while_the_one_that_added_them_still_runs : holding_a_dog_a_user_and_a_vocab
      {
         readonly IDependencyInjectionContainer _anotherStart;

         public in_another_start_of_the_application_while_the_one_that_added_them_still_runs() => _anotherStart = _composition.CloneAndBuild();

         protected override async Task DisposeAsyncInternal()
         {
            await _anotherStart.StopTheEngineAndDisposeAsync();
            await base.DisposeAsyncInternal();
         }

         [PCT] public void a_synchronous_one_that_gets_each_for_update_is_refused_the_tables_naming_the_start_that_holds_them() =>
            Invoking(() => _anotherStart.ScopeFactory.ExecuteUnitOfWork(GetEachForUpdateAndChangeIt))
              .Must().Throw<TimeoutException>().Which.Message
              .Must().Contain($"held for the memory image state store kept in the domain database's tables, by process {Environment.ProcessId} (");
      }
   }
}
