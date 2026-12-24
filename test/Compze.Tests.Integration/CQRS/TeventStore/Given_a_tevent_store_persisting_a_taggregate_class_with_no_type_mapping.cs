using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>A tevent store persisting <see cref="UserWithNoTypeMapping"/>, a class whose tevents are mapped and which is not: the store persists a<br/>
/// taggregate by its tevents alone, so it requires mappings only for those tevents.</summary>
public class Given_a_tevent_store_persisting_a_taggregate_class_with_no_type_mapping : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _userId = EntityId.New();

   protected Given_a_tevent_store_persisting_a_taggregate_class_with_no_type_mapping() =>
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new UserWithNoTypeMapping(dependencies)));

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   public class after_a_unit_of_work_creates_one : Given_a_tevent_store_persisting_a_taggregate_class_with_no_type_mapping
   {
      public after_a_unit_of_work_creates_one() =>
         _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().Create<UserWithNoTypeMapping>().Register("registered@example.com", "password", _userId));

      [PCT] public void the_reader_gets_it() => _container.RootResolver.Resolve<ITaggregateStoreReader>().Get<UserWithNoTypeMapping>(_userId).Email.Must().Be("registered@example.com");
   }

   ///<summary>A <see cref="User"/> by another class, which the integration specifications' type mappings leave out.</summary>
   class UserWithNoTypeMapping : User
   {
      public UserWithNoTypeMapping(TaggregateDependencies dependencies) : base(dependencies) {}

      static readonly TeventRouting<UserWithNoTypeMapping, IUserTevent> UserWithNoTypeMappingAppliers = Appliers.Extend<UserWithNoTypeMapping>(_ => {});
      protected override TeventRouting TeventAppliers => UserWithNoTypeMappingAppliers;
   }
}
