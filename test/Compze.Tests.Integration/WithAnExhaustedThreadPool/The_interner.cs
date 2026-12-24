using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.TypeIdentifiers;
using Compze.Internals.TypeIdentifiers.Interning;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithAnExhaustedThreadPool;

///<summary>The type-id interner over the domain database, as two deployments of an application, one before and one after the assembly of<br/>
/// <see cref="CQRS.UserRegistered"/> was reclassified from stable-named to mapped: each synchronous operation runs while the thread pool is exhausted<br/>
/// (<see cref="ExhaustedThreadPool"/>). One that finishes needs no pool thread. One that waits for one stalls whenever the pool<br/>
/// is busy, as it is under load.</summary>
///<remarks>Interning a type it hasn't interned before writes it under the interner's write lock, a lock of the database server's own.</remarks>
public class The_interner : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings());

   protected override void DisposeInternal() => _container.Dispose();

   static ITypeMap CreateStableNameTypeMap() => new TypeMapBuilder().UseStableNameStrategyForAssemblyContaining<CQRS.UserRegistered>().Build();

   static ITypeMap CreateMappedTypeMap() => new TypeMapBuilder().MapTypesFromAssemblyContaining<AssemblyTypeMapper>().Build();

   ITypeIdInterner CreateInterner(ITypeMap typeMap) => TypeIdInterner.For(_container.RootResolver.Resolve<ITypeIdInternerPersistence>(), typeMap);

   static TypeId GetUserRegisteredTypeId(ITypeMap map) => map.GetId(typeof(CQRS.UserRegistered));

   ///<summary>Nothing has used the database yet: the first call reserves it from the DbPool and creates the interner's tables.</summary>
   [Collection(nameof(ThreadPoolExhaustingSpecifications))]
   public class before_a_type_was_interned : The_interner
   {
      ///<summary>Longer than the default of <see cref="ExhaustedThreadPool.Run{TResult}"/>: reserving the database and<br/>
      /// creating the tables takes seconds on a busy database server.</summary>
      static readonly WaitTimeout DatabaseInitializationTimeout = WaitTimeout.Seconds(30);

      [PCT] public void a_synchronous_GetOrInternId_of_a_type_interns_it_as_an_id_that_GetTypeId_gives_the_type_for() =>
         ExhaustedThreadPool.RunWithTimeoutDump(() =>
         {
            var map = CreateMappedTypeMap();
            var interner = CreateInterner(map);
            return interner.GetTypeId(interner.GetOrInternId(GetUserRegisteredTypeId(map))).Type;
         }, DatabaseInitializationTimeout).Must().Be(typeof(CQRS.UserRegistered));
   }

   ///<summary>A deployment that classifies the type as stable interned it: the database holds its stable spelling only.</summary>
   [Collection(nameof(ThreadPoolExhaustingSpecifications))]
   public class after_a_type_was_interned_under_its_stable_spelling : The_interner
   {
      readonly int _internedId;

      public after_a_type_was_interned_under_its_stable_spelling()
      {
         var map = CreateStableNameTypeMap();
         _internedId = CreateInterner(map).GetOrInternId(GetUserRegisteredTypeId(map));
      }

      [PCT] public void a_synchronous_GetOrInternId_of_it_under_its_mapped_spelling_links_that_spelling_to_its_id() =>
         ExhaustedThreadPool.RunWithTimeoutDump(() =>
         {
            var map = CreateMappedTypeMap();
            return CreateInterner(map).GetOrInternId(GetUserRegisteredTypeId(map));
         }).Must().Be(_internedId);
   }

   ///<summary>A deployment that maps the type to its GUID interned it.</summary>
   [Collection(nameof(ThreadPoolExhaustingSpecifications))]
   public class after_a_type_was_interned_under_its_mapped_spelling : The_interner
   {
      readonly int _internedId;

      public after_a_type_was_interned_under_its_mapped_spelling()
      {
         var map = CreateMappedTypeMap();
         _internedId = CreateInterner(map).GetOrInternId(GetUserRegisteredTypeId(map));
      }

      [PCT] public void a_synchronous_GetTypeId_of_its_id_through_a_new_interner_gives_the_type() =>
         ExhaustedThreadPool.RunWithTimeoutDump(() => CreateInterner(CreateMappedTypeMap()).GetTypeId(_internedId).Type).Must().Be(typeof(CQRS.UserRegistered));

      [PCT] public void a_synchronous_GetOrInternId_of_it_through_a_new_interner_gives_its_id() =>
         ExhaustedThreadPool.RunWithTimeoutDump(() =>
         {
            var map = CreateMappedTypeMap();
            return CreateInterner(map).GetOrInternId(GetUserRegisteredTypeId(map));
         }).Must().Be(_internedId);
   }
}
