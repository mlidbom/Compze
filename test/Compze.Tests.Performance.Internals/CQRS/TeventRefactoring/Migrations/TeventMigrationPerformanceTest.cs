using Compze.SystemBX;
using Compze.Tests.Common.Teventive;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Performance;
using Compze.Tests.Common;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.TeventRefactoring.Migrations;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Internals.Contracts;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations.Tevents;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.UnitOfWork;

namespace Compze.Tests.Performance.Internals.CQRS.TeventRefactoring.Migrations;

[LongRunning]
public class TeventMigrationPerformanceTest : TeventMigrationTestBase
{
   readonly TestTaggregate _taggregate;
   readonly IDependencyInjectionContainer? _container;
   IReadOnlyList<ITeventMigration> _currentMigrations;
   public TeventMigrationPerformanceTest()
   {
      var historyTypes = EnumerableBX.OfTypes<Ec1>()
                                     .Concat(
                                         1.Through(10)
                                          .SelectMany(
                                              _ => 1.Through(10)
                                                    .Select(_ => typeof(E1))
                                                    .Concat(EnumerableBX.OfTypes<E2, E4, E6, E8>()))).ToList();


      _currentMigrations = Enumerable.Empty<ITeventMigration>().ToList();
      _container = CreateContainerForTeventStoreType(migrationsFactory: () => _currentMigrations, TimeProvider.System, PerformanceTestDatabases.CommitDurability);

      _taggregate = new TestTaggregate(_container.RootResolver.Resolve<TaggregateDependencies>());
      var published = new PublishedTeventRecorder(_taggregate);
      _taggregate.PublishTeventsOfTypes(EntityId.New(), historyTypes);

      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TeventStore().SaveSingleTaggregateTevents(published.All.Cast<ITaggregateTevent<ITaggregateTeventWithIdentity>>().ToList()));
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null)
         await _container.StopEngineAndDisposeAsync();
   }

   async Task AssertUncachedAndCachedTaggregateLoadTimes(TimeSpan maxUncachedLoadTime, TimeSpan maxCachedLoadTime, IReadOnlyList<ITeventMigration> migrations)
   {
      _currentMigrations = migrations;

      IDependencyInjectionContainer? clonedContainer = null;

      await TimeAsserter.ExecuteAsync(
         description: "Uncached loading",
         maxTotal: maxUncachedLoadTime,
         setup: () => clonedContainer = _container!.CloneAndBuild(),
         tearDownAsync: async Task () => await clonedContainer._assert().NotNull().StopEngineAndDisposeAsync(),
         action: () =>
         {
            LoadWithClonedContainer(clonedContainer!);
            return Task.CompletedTask;
         });

      await _container!.CloneAndBuild().UseThenStopEngineAndDisposeAsync(cachingContainer =>
      {
         LoadWithClonedContainer(cachingContainer); //Warm up cache

         TimeAsserter.Execute(
            description: "Cached loading",
            maxTotal: maxCachedLoadTime,
            action: () => LoadWithClonedContainer(cachingContainer));
      });

      return;

      void LoadWithClonedContainer(IDependencyInjectionContainer container) => container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater()
                                                                                                                   .GetForUpdate<TestTaggregate>(_taggregate.Id));
   }

   [PCT]  public async Task With_four_migrations_mutation_that_all_actually_changes_things_uncached_loading_takes_less_than_X_milliseconds_cached_less_than_Y_milliseconds()
   {
      var teventMigrations = EnumerableBX.Create<ITeventMigration>(
         Before<E2>.Insert<E3>(),
         Before<E4>.Insert<E5>(),
         Before<E6>.Insert<E7>(),
         Before<E8>.Insert<E9>()
      ).ToArray();

      await AssertUncachedAndCachedTaggregateLoadTimes(
         maxUncachedLoadTime: TestEnv.SqlLayer.ValueFor(msSql: 35, mySql: 75, pgSql: 35).Milliseconds().EnvMultiply(instrumented: 2.5),
         maxCachedLoadTime: TestEnv.SqlLayer.ValueFor(msSql: 2, mySql: 5, pgSql: 5).Milliseconds().EnvMultiply(instrumented: 2.5),
         teventMigrations);
   }

   [PCT]  public async Task With_four_migrations_that_change_nothing_uncached_loading_takes_less_than_X_milliseconds_cached_less_than_X_milliseconds()
   {
      var teventMigrations = EnumerableBX.Create<ITeventMigration>(
         Before<E3>.Insert<E1>(),
         Before<E5>.Insert<E1>(),
         Before<E7>.Insert<E1>(),
         Before<E9>.Insert<E1>()
      ).ToArray();

      await AssertUncachedAndCachedTaggregateLoadTimes(
         maxUncachedLoadTime: TestEnv.SqlLayer.ValueFor(msSql: 8, mySql: 40, pgSql: 40).Milliseconds().EnvMultiply(instrumented: 2.5),
         maxCachedLoadTime: TestEnv.SqlLayer.ValueFor(msSql: 2, mySql: 5, pgSql: 5).Milliseconds().EnvMultiply(instrumented: 2),
         teventMigrations);
   }

   [PCT]  public async Task When_there_are_no_migrations_uncached_loading_takes_less_than_X_milliseconds_cached_less_than_Y_milliseconds()
   {
      var teventMigrations = EnumerableBX.Create<ITeventMigration>().ToArray();
      await AssertUncachedAndCachedTaggregateLoadTimes(
         maxUncachedLoadTime: TestEnv.SqlLayer.ValueFor(msSql: 30, mySql: 45, pgSql: 40).Milliseconds().EnvMultiply(instrumented: 3),
         maxCachedLoadTime: TestEnv.SqlLayer.ValueFor(msSql: 2, mySql: 3, pgSql: 8).Milliseconds().EnvMultiply(instrumented: 2.5),
         teventMigrations);
   }
}
