using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations.Tevents;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventRefactoring.Migrations;

///<summary>A tevent store holding a taggregate whose stored tevents include an <see cref="E1"/>, which a migration added after they were<br/>
/// stored replaces with an <see cref="E5"/>: persisting the migrations rewrites the stored tevents, the tevent store's one bulk write.</summary>
public class Given_a_tevent_store_holding_a_taggregate_whose_tevents_a_migration_replaces : TeventMigrationTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _taggregateId = EntityId.New();
   IReadOnlyList<ITeventMigration> _migrations = [];

   protected Given_a_tevent_store_holding_a_taggregate_whose_tevents_a_migration_replaces()
   {
      _container = CreateContainerForTeventStoreType(() => _migrations);
      _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().Add(TestTaggregate.FromTevents(_taggregateId, EnumerableCE.OfTypes<Ec1, E1>())));
      _migrations = [Replace<E1>.With<E5>()];
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class while_every_thread_pool_thread_is_held : Given_a_tevent_store_holding_a_taggregate_whose_tevents_a_migration_replaces
   {
      [PCT] public void a_synchronous_persisting_of_the_migrations_stores_the_E5_in_place_of_the_E1() =>
         EveryThreadPoolThreadHeld.Run(() =>
         {
            _container.ExecuteInIsolatedScope(scope => scope.TeventStore().PersistMigrations());
            return _container.ExecuteInIsolatedScope(scope => scope.TeventStore().ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                    .Select(it => it.Tevent.GetType().Name)
                                                                    .ToList());
         }).Must().SequenceEqual([nameof(Ec1), nameof(E5)]);
   }
}
