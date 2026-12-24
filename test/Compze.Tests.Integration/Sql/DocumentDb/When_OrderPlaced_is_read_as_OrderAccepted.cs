using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Exceptions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Tests.Common.Matrix;
using static Compze.Tests.Integration.Sql.DocumentDb.MergedDocumentMappings;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_OrderPlaced_is_read_as_OrderAccepted : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly IDependencyInjectionContainer _before;
   readonly IDependencyInjectionContainer _after;
   readonly EntityId _placed = EntityId.New();
   readonly EntityId _accepted = EntityId.New();

   public When_OrderPlaced_is_read_as_OrderAccepted()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      TestEnv.SqlLayer.RegisterDbPool(builder.Registrar);
      _root = builder.Build();
      _before = OpenDatabase(PlacedMapping.Original);
      _after = OpenDatabase(PlacedMapping.Retired);
   }

   IDependencyInjectionContainer OpenDatabase(PlacedMapping placedMapping)
   {
      var builder = _root.CreateCloneContainerBuilder();
      builder.Registrar.Register(Singleton.For<ITypeMap>().Instance(MergedDocumentMappings.Build(placedMapping)))
             .RegisterMatrixStandaloneStorage("orders").DocumentDb();
      return builder.Build();
   }

   protected override void DisposeInternal()
   {
      _after.Dispose();
      _before.Dispose();
      _root.Dispose();
   }

   void SaveOriginals(EntityId placed, EntityId accepted) =>
      _before.ScopeFactory.ExecuteUnitOfWork(scope =>
      {
         scope.DocumentDbUpdater().Save(new OrderPlaced { Id = placed, Description = "placed" });
         scope.DocumentDbUpdater().Save(new OrderAccepted { Id = accepted, Description = "accepted" });
      });

   [PCT] public void reading_a_document_does_not_materialize_an_unrelated_payload_at_the_same_key()
   {
      var largeValue = new string('x', 512 * 1024);
      _after.ScopeFactory.ExecuteUnitOfWork(scope =>
      {
         scope.DocumentDbUpdater().Save(_accepted, largeValue);
         scope.DocumentDbUpdater().Save(new OrderAccepted { Id = _accepted, Description = "small" });
      });

      ManagedAllocation.Measure(() => _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_accepted)))
                       .Must().Satisfy(it => it.Bytes < largeValue.Length);
   }

   [PCT] public void new_documents_use_the_surviving_types_own_id()
   {
      SaveOriginals(_placed, _accepted);
      var newOrder = new OrderAccepted { Description = "new" };
      _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(newOrder));
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(newOrder.Id)).Description.Must().Be("new");
   }

   [PCT] public void an_id_for_a_retired_type_alone_is_never_claimed_by_the_survivor()
   {
      var oldMap = _before.RootResolver.Resolve<ITypeMap>();
      var newMap = _after.RootResolver.Resolve<ITypeMap>();
      var retired = _before.RootResolver.Resolve<ITypeIdInterner>().GetOrInternId(oldMap.GetId(typeof(List<OrderPlaced[]>)));
      var survivor = newMap.GetId(typeof(List<OrderAccepted[]>));
      var interner = _after.RootResolver.Resolve<ITypeIdInterner>();
      interner.GetTypeId(retired).Must().Be(survivor);
      (interner.GetOrInternId(survivor) != retired).Must().BeTrue();
      _before.RootResolver.Resolve<ITypeIdInterner>().GetTypeId(interner.GetOrInternId(survivor)).Type.Must().Be(survivor.Type);
   }

   [PCT] public void a_cached_types_ids_include_a_late_retired_id_after_the_next_reload()
   {
      var merged = _after.RootResolver.Resolve<ITypeIdInterner>();
      var survivor = _after.RootResolver.Resolve<ITypeMap>().GetId(typeof(OrderAccepted));
      var ownId = merged.GetOrInternId(survivor);
      merged.GetInternedIds(survivor).Single().Must().Be(ownId);

      var retired = _before.RootResolver.Resolve<ITypeMap>().GetId(typeof(OrderPlaced));
      var retiredId = _before.RootResolver.Resolve<ITypeIdInterner>().GetOrInternId(retired);
      merged.GetInternedIds(survivor).Single().Must().Be(ownId);
      merged.GetTypeId(retiredId).Must().Be(survivor);
      merged.GetInternedIds(survivor).ToHashSet().SetEquals([ownId, retiredId]).Must().BeTrue();
      merged.GetOrInternId(survivor).Must().Be(ownId);
   }

   [PCT] public void a_stale_bulk_filter_cannot_allow_a_save_to_create_a_key_collision()
   {
      _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderAccepted { Id = _accepted }));
      _before.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderPlaced { Id = _placed }));
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAllIds<OrderAccepted>().Single()).Must().Be(_accepted.Value);

      Invoking(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDb().Add(_placed, new OrderAccepted { Id = _placed }, [])))
         .Must().Throw<AttemptToSaveAlreadyPersistedValueException>();
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAllIds<OrderAccepted>().Count()).Must().Be(2);
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet<OrderAccepted>(_placed, out _)).Must().BeFalse();
   }

   [PCT] public void a_mutation_rejects_a_second_document_added_by_an_old_deployment_after_the_cache_was_warmed()
   {
      _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderAccepted { Id = _accepted, Description = "accepted" }));
      _before.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderPlaced { Id = _accepted, Description = "placed" }));
      AssertCollision(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDb().Remove(_accepted, typeof(OrderAccepted))), _accepted);
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_accepted)).Description.Must().Be("accepted");
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderPlaced>(_accepted)).Description.Must().Be("placed");
   }

   [PCT] public void an_explicit_update_of_an_unchanged_document_leaves_a_later_collision_untouched()
   {
      _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderAccepted { Id = _accepted }));
      _after.ScopeFactory.ExecuteInIsolatedScope(scope =>
      {
         var documents = scope.DocumentDb();
         var originals = new Dictionary<Type, Dictionary<string, string>>();
         documents.TryGet<OrderAccepted>(_accepted, typeof(OrderAccepted), out var order, originals, useUpdateLock: false).Must().BeTrue();
         _before.ScopeFactory.ExecuteUnitOfWork(old => old.DocumentDbUpdater().Save(new OrderPlaced { Id = _accepted }));
         documents.Update([new(_accepted.ToString(), order!)], originals);
         AssertCollision(() => documents.TryGet<OrderAccepted>(_accepted, typeof(OrderAccepted), out _, originals, useUpdateLock: false), _accepted);
      });
   }

   [PCT] public void an_unmapped_row_leaves_the_key_available_until_its_type_is_read_as_the_survivor()
   {
      _before.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderPlaced { Id = _placed, Description = "placed" }));
      using(var withoutPlaced = OpenDatabase(PlacedMapping.Absent))
      {
         withoutPlaced.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderAccepted { Id = _placed, Description = "accepted" }));
         withoutPlaced.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_placed)).Description.Must().Be("accepted");
      }

      AssertCollision(() => _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_placed)), _placed);
      AssertCollision(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Delete<OrderAccepted>(_placed)), _placed);
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderPlaced>(_placed)).Description.Must().Be("placed");
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_placed)).Description.Must().Be("accepted");
   }

   [PCT] public void both_GUIDs_already_linked_to_one_id_work_until_the_merge_is_undone()
   {
      var old = _before.RootResolver.Resolve<ITypeMap>();
      var retired = old.GetId(typeof(OrderPlaced));
      var survivor = old.GetId(typeof(OrderAccepted));
      var id = _before.RootResolver.Resolve<ITypeIdInterner>().GetOrInternId(retired);
      var database = _before.RootResolver.Resolve<ITypeIdInternerPersistence>();
      database.MutateUnderWriteLock(writer => { writer.AddSpelling(id, survivor.CanonicalString); return id; });

      var merged = _after.RootResolver.Resolve<ITypeIdInterner>();
      merged.GetTypeId(id).Must().Be(survivor);
      merged.GetOrInternId(survivor).Must().Be(id);
      merged.GetInternedIds(survivor).Single().Must().Be(id);

      var failure = Invoking(() => TypeIdInterner.For(database, old).GetTypeId(id)).Must().Throw<InvalidOperationException>().Which;
      failure.Message.Must().Contain($"id {id}");
      failure.Message.Must().Contain(retired.CanonicalString);
      failure.Message.Must().Contain(survivor.CanonicalString);
   }

   [PCT] public void individual_and_bulk_reads_find_documents_under_both_ids()
   {
      SaveOriginals(_placed, _accepted);
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_placed)).Description.Must().Be("placed");
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_accepted)).Description.Must().Be("accepted");
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAllIds<OrderAccepted>().ToHashSet())
            .SetEquals([_placed.Value, _accepted.Value]).Must().BeTrue();
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAll<OrderAccepted>().Count()).Must().Be(2);
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().GetAll<OrderAccepted>([_placed, _accepted]).Count()).Must().Be(2);
   }

   [PCT] public void updating_a_retired_document_writes_it_under_the_surviving_types_id()
   {
      SaveOriginals(_placed, _accepted);
      _after.ScopeFactory.ExecuteUnitOfWork(scope => { scope.DocumentDbUpdater().GetForUpdate<OrderAccepted>(_placed).Description = "changed"; });
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_placed)).Description.Must().Be("changed");
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet<OrderPlaced>(_placed, out _)).Must().BeFalse();
   }

   [PCT] public void deleting_a_retired_document_leaves_the_other_document_readable()
   {
      SaveOriginals(_placed, _accepted);
      _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Delete<OrderAccepted>(_placed));
      _before.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet<OrderPlaced>(_placed, out _)).Must().BeFalse();
      _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_accepted)).Description.Must().Be("accepted");
   }

   [PCT] public void adding_a_document_with_a_retired_documents_key_is_rejected()
   {
      // Intern the survivor first. The historical smaller-id choice would now insert a second document under this key.
      var before = _before.RootResolver.Resolve<ITypeMap>();
      _before.RootResolver.Resolve<ITypeIdInterner>().GetOrInternId(before.GetId(typeof(OrderAccepted)));
      SaveOriginals(_placed, _accepted);
      var duplicate = new OrderAccepted { Id = _placed };
      Invoking(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDb().Add(_placed, duplicate, []))).Must().Throw<AttemptToSaveAlreadyPersistedValueException>();
   }

   [PCT] public void colliding_keys_report_how_to_recover_and_preserve_every_document()
   {
      SaveOriginals(_placed, _placed);
      SaveOriginals(_accepted, _accepted);
      AssertCollision(() => _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<OrderAccepted>(_placed)), _placed);
      AssertCollision(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDb().Remove(_placed, typeof(OrderAccepted))), _placed);
      AssertCollision(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDb().Update([new(_placed.ToString(), new OrderAccepted { Id = _placed })], [])), _placed);
      AssertCollision(() => _after.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(new OrderAccepted { Id = _placed })), _placed);
      AssertCollision(() => _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAll<OrderAccepted>().ToArray()), _placed, _accepted);
      AssertCollision(() => _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().GetAll<OrderAccepted>([_placed, _accepted]).ToArray()), _placed, _accepted);
      AssertCollision(() => _after.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbBulkReader().GetAllIds<OrderAccepted>().ToArray()), _placed, _accepted);
      foreach(var key in new[] { _placed, _accepted })
         _before.ScopeFactory.ExecuteInIsolatedScope(scope =>
         {
            scope.DocumentDbReader().Get<OrderPlaced>(key).Description.Must().Be("placed");
            scope.DocumentDbReader().Get<OrderAccepted>(key).Description.Must().Be("accepted");
         });
   }

   static void AssertCollision(Action action, params EntityId[] keys)
   {
      var message = action.Must().Throw<InvalidOperationException>().Which.Message;
      foreach(var key in keys) message.ToUpperInvariant().Must().Contain(key.ToString().ToUpperInvariant());
      message.Must().Contain("Remove the ReadRetiredTypeAs declaration, resolve the duplicate keys, then declare the merge again");
   }
}
