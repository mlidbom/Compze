using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations.Tevents;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.TeventRefactoring.Migrations;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Xunit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>A tevent store holding a taggregate whose stored tevents include an <see cref="E1"/>, which a migration added after they were<br/>
/// stored replaces with an <see cref="E5"/>: persisting the migrations rewrites the stored tevents, the tevent store's one bulk write.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class The_tevent_store_with_a_migration_that_replaces_a_stored_tevent : TeventMigrationTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _taggregateId = EntityId.New();
   IReadOnlyList<ITeventMigration> _migrations = [];

   public The_tevent_store_with_a_migration_that_replaces_a_stored_tevent()
   {
      _container = CreateContainerForTeventStoreType(() => _migrations, TimeProvider.System);
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => TestTaggregate.FromTevents(unitOfWork.TaggregateStoreUpdater(), _taggregateId, EnumerableBX.OfTypes<Ec1, E1>()));
      _migrations = [Replace<E1>.With<E5>()];
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void a_synchronous_persisting_of_the_migrations_stores_the_E5_in_place_of_the_E1() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TeventStore().PersistMigrations());
         return _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TeventStore().ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                 .Select(it => it.Tevent.GetType().Name)
                                                                 .ToList());
      }).Must().SequenceEqual([nameof(Ec1), nameof(E5)]);
}
