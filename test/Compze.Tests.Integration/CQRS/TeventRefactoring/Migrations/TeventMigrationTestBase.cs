using Compze.DbPool;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using Compze.Internals.Testing;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Infrastructure;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.Teventive.TeventStore.Wiring;
using Microsoft.Extensions.Time.Testing;
using Compze.UnitOfWork;

// ReSharper disable AccessToModifiedClosure

namespace Compze.Tests.Integration.CQRS.TeventRefactoring.Migrations;

//refactor: this test. It is too monolithic and hard to read and extend.
public abstract class TeventMigrationTestBase : UniversalTestBase
{
   static ILogger Log => CompzeLogger.For<TeventMigrationTestBase>();

   internal static async Task RunMigrationTestAsync(params MigrationScenario[] scenarios)
   {
      Log.Info($"###############$$$$$$$Running {scenarios.Length} scenario(s)");

      IList<ITeventMigration> migrations = new List<ITeventMigration>();
      var clock = new FakeTimeProvider();
      await using var container = CreateContainerForTeventStoreType(() => [.. migrations], clock);
      try
      {
         var scenarioIndex = 1;
         foreach(var migrationScenario in scenarios)
         {
            clock.Advance(1.Hours());
            migrations = [.. migrationScenario.Migrations];
            await RunScenarioWithTeventStoreType(migrationScenario, container, clock, migrations, scenarioIndex++);
         }
      }
      finally
      {
         await container.StopEngineAsync();
      }
   }

   static async Task RunScenarioWithTeventStoreType(MigrationScenario scenario, IDependencyInjectionContainer container, FakeTimeProvider clock, IList<ITeventMigration> migrations, int indexOfScenarioInBatch)
   {
      var startingMigrations = migrations.ToList();
      migrations.Clear();

      IReadOnlyList<ITaggregateTeventWithIdentity> teventsInStoreAtStart;
      {
         using var scope = container.ScopeFactory.BeginScope(); //Why is this needed? It fails without it but I do not understand why...
         var teventStore = scope.Resolver.Resolve<ITeventStore>();
         teventsInStoreAtStart = [.. teventStore.ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize().SelectTevents()];
      }

      Log.Info($"\n########Running Scenario {indexOfScenarioInBatch}");

      var dependencies = container.RootResolver.Resolve<TaggregateDependencies>();
      var original = TestTaggregate.FromTevents(dependencies, scenario.TaggregateId, scenario.OriginalHistory).History.ToList();

      Log.Info("Original History: ");
      original.ForEach(e => Log.Info($"      {e}"));

      var expected = TestTaggregate.FromTevents(dependencies, scenario.TaggregateId, scenario.ExpectedHistory)
                                   .History.ToList();
      var expectedCompleteTeventStoreStream = teventsInStoreAtStart.Concat(expected)
                                                                   .ToList();

      Log.Info("Expected History: ");
      expected.ForEach(e => Log.Info($"      {e}"));

      var initialTaggregate = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => TestTaggregate.FromTevents(unitOfWork.TaggregateStoreUpdater(), scenario.TaggregateId, scenario.OriginalHistory));

      clock.Advance(1.Hours()); //So that a tevent a migration stamped with the time it ran would differ from the expected one.
      startingMigrations.ForEach(migrations.Add);
      ClearCache(container);

      var migratedHistory = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                 .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                          .History;

      AssertStreamsAreIdenticalExceptForEventIds(expected, migratedHistory, "Loaded un-cached taggregate");

      var migratedCachedHistory = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                       .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                                .History;
      AssertStreamsAreIdenticalExceptForEventIds(expected, migratedCachedHistory, "Loaded cached taggregate");

      Log.Info("  Streaming all tevents in store");
      var streamedTevents = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TeventStore()
                                                                                                 .ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                                                 .SelectTevents()
                                                                                                 .ToList());

      AssertStreamsAreIdenticalExceptForEventIds(expectedCompleteTeventStoreStream, streamedTevents, "Streaming all tevents in store");

      //Make sure that other processes that might be using the same taggregate also keep working as we persist the migrations.
      var clonedContainer = container.CloneAndBuild();
      try
      {
         migratedHistory = clonedContainer.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                            .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                               .History;
         AssertStreamsAreIdenticalExceptForEventIds(expected, migratedHistory, "Loaded taggregate");

         Log.Info("  Persisting migrations");
         using var persistScope = container.ScopeFactory.BeginScope();
         persistScope.Resolver.TeventStore()
                     .PersistMigrations();

         migratedHistory = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                         .History;
         AssertStreamsAreIdenticalExceptForEventIds(expected, migratedHistory, "Loaded taggregate");

         migratedHistory = clonedContainer.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                            .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                               .History;
      }
      finally
      {
         await clonedContainer.StopEngineAndDisposeAsync();
      }

      AssertStreamsAreIdenticalExceptForEventIds(expected, migratedHistory, "Loaded taggregate");

      Log.Info("Streaming all tevents in store");
      streamedTevents = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TeventStore()
                                                                                             .ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                                             .SelectTevents()
                                                                                             .ToList());
      AssertStreamsAreIdenticalExceptForEventIds(expectedCompleteTeventStoreStream, streamedTevents, "Streaming all tevents in store");

      Log.Info("  Disable all migrations so that none are used when reading from the tevent stores");
      migrations.Clear();

      migratedHistory = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                             .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                      .History;
      AssertStreamsAreIdenticalExceptForEventIds(expected, migratedHistory, "loaded taggregate");

      Log.Info("Streaming all tevents in store");
      streamedTevents = container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TeventStore()
                                                                                             .ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                                             .SelectTevents()
                                                                                             .ToList());
      AssertStreamsAreIdenticalExceptForEventIds(expectedCompleteTeventStoreStream, streamedTevents, "Streaming all tevents in store");

      Log.Info("Cloning service locator / starting new instance of application");
      var clonedContainer2 = container.CloneAndBuild();
      try
      {
         migratedHistory = clonedContainer2.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                              .GetForUpdate<TestTaggregate>(initialTaggregate.Id))
                                                .History;
         AssertStreamsAreIdenticalExceptForEventIds(expected, migratedHistory, "Loaded taggregate");

         Log.Info("Streaming all tevents in store");
         streamedTevents = clonedContainer2.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TeventStore()
                                                                                                              .ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                                                              .SelectTevents()
                                                                                                              .ToList());
         AssertStreamsAreIdenticalExceptForEventIds(expectedCompleteTeventStoreStream, streamedTevents, "Streaming all tevents in store");
      }
      finally
      {
         await clonedContainer2.StopEngineAndDisposeAsync();
      }
   }

   protected static void ClearCache(IDependencyInjectionContainer container)
   {
      container.ScopeFactory.ExecuteInIsolatedScope(scope =>
      {
         scope.Resolve<ITeventCache>().Clear();
      });
   }

   ///<summary>A container whose tevent store persists <see cref="TestTaggregate"/>, with the migrations <paramref name="migrationsFactory"/><br/>
   /// gives, and whose clock is <paramref name="clock"/>, so that its tevents' stamps are the clock's time, not the moment they were published.<br/>
   /// Its database's commits wait for the disk as <paramref name="durability"/> says: a performance test requests<br/>
   /// <see cref="PerformanceTestDatabases.CommitDurability"/>.</summary>
   protected static IDependencyInjectionContainer CreateContainerForTeventStoreType(Func<IReadOnlyList<ITeventMigration>> migrationsFactory, TimeProvider clock,
                                                                                    CommitDurability durability = CommitDurability.Fastest)
   {
      var container = TestEnv.DIContainer.CreateContainerForTesting(registrar => registrar.RequireIntegrationTestTypeMappings()
                                                                                          .Register(Singleton.For<TimeProvider>().Instance(clock)),
                                                                    register => register.TeventStoreWithMigrations(migrationsFactory, store => store.Taggregate(dependencies => new TestTaggregate(dependencies))),
                                                                    selectDbPool: registrar => registrar.RegisterMatrixDbPoolIfNeeded(durability: durability));

      return container;
   }

   internal static void AssertStreamsAreIdenticalExceptForEventIds(IReadOnlyList<ITaggregateTeventWithIdentity> expected, IReadOnlyList<ITaggregateTeventWithIdentity> migratedHistory, string descriptionOfHistory)
   {
      Log.Info($"Comparing histories for : {descriptionOfHistory}");
      migratedHistory.ToList().Must(serialization: it => it.ExcludeMember(history => history.First().Id))
                     .DeepEqualPrivate([.. expected]);
   }
}


