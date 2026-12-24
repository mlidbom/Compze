using System.Data.Common;
using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Tests.Common.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.xUnitBDD;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Serialization;

public class When_a_taggregate_stores_a_union : UniversalTestBase
{
   const string AddressId = "61757900-fd80-45c1-8c31-e33e1db5ab01, 0";
   const string DepotId = "61757900-fd80-45c1-8c31-e33e1db5ab02, 0";
   readonly TemporaryDirectory _folder = new();
   readonly EntityId _address = EntityId.New();
   readonly EntityId _depot = EntityId.New();
   ///<summary>Holds the reservation of the tevent store's database, which each of the tevent store containers declares: created by the<br/>
   /// first, since only a specification run for a combination of pluggable components can reserve one.</summary>
   IDependencyInjectionContainer? _teventDatabaseReservation;
   const string TeventDatabase = "tevents";

   [PCT] public async Task replay_rejects_a_creation_tevent_missing_the_union_its_constructor_restores()
   {
      await TeventStore().UseThenStopEngineAndDisposeAsync(writer =>
         writer.ScopeFactory.ExecuteUnitOfWork(scope => Delivery.Book(scope.Resolve<ITaggregateStoreUpdater>(), _address, new CollectAtDepot())));
      ChangeStoredCreationTevent(it => it.Remove("ShipTo").Must().BeTrue());

      await TeventStore().UseThenStopEngineAndDisposeAsync(reader =>
         Invoking(() => reader.RootResolver.Resolve<ITaggregateStoreReader>().Get<Delivery>(_address))
           .Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo"));
   }

   [PCT] public async Task replay_rejects_an_unknown_member_of_the_stored_creation_tevent()
   {
      await TeventStore().UseThenStopEngineAndDisposeAsync(writer =>
         writer.ScopeFactory.ExecuteUnitOfWork(scope => Delivery.Book(scope.Resolve<ITaggregateStoreUpdater>(), _address, new CollectAtDepot())));
      ChangeStoredCreationTevent(it => it["Instructions"] = "At the side door");

      await TeventStore().UseThenStopEngineAndDisposeAsync(reader =>
         Invoking(() => reader.RootResolver.Resolve<ITaggregateStoreReader>().Get<Delivery>(_address))
           .Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Instructions")]"""));
   }

   [PCT] public async Task replaying_tevents_in_another_container_restores_both_destinations()
   {
      await TeventStore().UseThenStopEngineAndDisposeAsync(BookBoth);
      await TeventStore().UseThenStopEngineAndDisposeAsync(CheckBoth);
   }

   [XF] public async Task the_snapshot_files_hold_the_case_identity_and_value_and_another_container_restores_both()
   {
      await CreateSnapshotStore().UseThenStopEngineAndDisposeAsync(writer =>
      {
         BookBoth(writer);
         var files = writer.RootResolver.Resolve<ITaggregateJsonFiles>();
         ReadDestination(files.GetPath<Delivery>(_address)).ToJsonString().Must().Be($$$"""{"$type":"{{{AddressId}}}","$value":{"Street":"High Street"}}""");
         ReadDestination(files.GetPath<Delivery>(_depot)).ToJsonString().Must().Be($$$"""{"$type":"{{{DepotId}}}","$value":{}}""");
      });

      await CreateSnapshotStore().UseThenStopEngineAndDisposeAsync(CheckBoth);
   }

   [XF] public async Task a_snapshot_using_the_identity_of_the_case_before_its_rename_restores_the_StreetAddress()
   {
      // The persisted contract of PostalAddress(string street), now StreetAddress with the same TypeId.
      var json = $$$"""{"Id":"{{{_address.Value}}}","ShipTo":{"$value":{"Street":"Old Road"},"$type":"{{{AddressId}}}"}}""";
      await CreateSnapshotStore().UseThenStopEngineAndDisposeAsync(reader =>
      {
         var read = (Delivery)reader.RootResolver.Resolve<ITaggregateJsonFiles>().DeserializeTaggregate(typeof(Delivery), json);
         ((StreetAddress)read.ShipTo.Value).Street.Must().Be("Old Road");
      });
   }

   [XF] public async Task a_missing_member_or_an_invalid_case_envelope_is_rejected_naming_the_snapshot_member()
   {
      await CreateSnapshotStore().UseThenStopEngineAndDisposeAsync(reader =>
      {
         var files = reader.RootResolver.Resolve<ITaggregateJsonFiles>();
         AssertSnapshotRejected($$$"""{"Id":"{{{_address.Value}}}"}""");
         string[] invalidEnvelopes =
         [
            "null", "{}", """{"Value":{}}""", """{"$type":42,"$value":{}}""", $$$"""{"$type":"{{{DepotId}}}"}""",
            $$$"""{"$type":"{{{DepotId}}}","$value":{},"extra":1}""",
            $$$"""{"$type":"{{{DepotId}}}","$type":"{{{AddressId}}}","$value":{}}""",
            """{"$type":"017f4169-a98e-4454-b02b-fa4d7f0a9514, 0","$value":{}}""",
            """{"$type":"d8cd9b72-2e95-41cd-a736-a6258ac6ef6b, 0","$value":{}}""",
            """{"$type":"System.Guid, System.Private.CoreLib","$value":"6d9fc523-7f57-4b6c-8e11-4facb31c12eb"}""",
            """{"$type":"System.String, System.Private.CoreLib","$value":123}""",
            """{"$type":"System.Int32, System.Private.CoreLib","$value":"123"}""",
            """{"$type":"System.Int32, System.Private.CoreLib","$value":1.5}""",
            $$$"""{"$type":"{{{AddressId}}}","$value":7}""", $$$"""{"$type":"{{{AddressId}}}","$value":null}"""
         ];
         foreach(var envelope in invalidEnvelopes)
            AssertSnapshotRejected($$$"""{"Id":"{{{_address.Value}}}","ShipTo":{{{envelope}}}}""");
         return;

         void AssertSnapshotRejected(string json) =>
            Invoking(() => files.DeserializeTaggregate(typeof(Delivery), json)).Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo");
      });
   }

   [PCT] public async Task an_unwritable_creation_tevent_leaves_no_committed_delivery()
   {
      await TeventStore().UseThenStopEngineAndDisposeAsync(writer =>
         Invoking(() => writer.ScopeFactory.ExecuteUnitOfWork(scope => Delivery.Book(scope.Resolve<ITaggregateStoreUpdater>(), _address, default)))
           .Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo"));
      await TeventStore().UseThenStopEngineAndDisposeAsync(reader =>
         reader.RootResolver.Resolve<ITaggregateStoreReader>().TryGet<Delivery>(_address, out _).Must().BeFalse());
   }

   [XF] public async Task an_unwritable_snapshot_leaves_no_delivery_for_a_fresh_store()
   {
      await CreateSnapshotStore().UseThenStopEngineAndDisposeAsync(writer =>
         Invoking(() => writer.ScopeFactory.ExecuteUnitOfWork(scope => Delivery.Book(scope.Resolve<ITaggregateStoreUpdater>(), _address, default)))
           .Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo"));
      await CreateSnapshotStore().UseThenStopEngineAndDisposeAsync(reader =>
         reader.RootResolver.Resolve<ITaggregateStoreReader>().TryGet<Delivery>(_address, out _).Must().BeFalse());
   }

   static JsonNode ReadDestination(string path) => JsonNode.Parse(File.ReadAllText(path))!["ShipTo"]!;

   void BookBoth(IDependencyInjectionContainer writer) => writer.ScopeFactory.ExecuteUnitOfWork(scope =>
   {
      var deliveries = scope.Resolve<ITaggregateStoreUpdater>();
      Delivery.Book(deliveries, _address, new StreetAddress("High Street"));
      Delivery.Book(deliveries, _depot, new CollectAtDepot());
   });

   void CheckBoth(IDependencyInjectionContainer reader)
   {
      var deliveries = reader.RootResolver.Resolve<ITaggregateStoreReader>();
      deliveries.Get<Delivery>(_address).ShipTo.Value.Must().BeExactType<StreetAddress>().Actual.Street.Must().Be("High Street");
      deliveries.Get<Delivery>(_depot).ShipTo.Value.Must().BeExactType<CollectAtDepot>();
   }

   IDependencyInjectionContainer CreateSnapshotStore()
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      builder.Registrar.RequireIntegrationTestTypeMappings().LocalTessagingEngine(_ => {}).MemoryImageStateStore(store => store.Taggregate(dependencies => new Delivery(dependencies))
         .StoreInJsonFiles(_folder.Directory, files => files.UseFolder<Delivery>("deliveries")));
      return builder.Build();
   }

   IDependencyInjectionContainer TeventStore()
   {
      _teventDatabaseReservation ??= TeventDatabaseReservation();
      var builder = _teventDatabaseReservation.CreateCloneContainerBuilder();
      builder.Registrar.RegisterMatrixStandaloneStorage(TeventDatabase).TeventStore(store => store.Taggregate(dependencies => new Delivery(dependencies))).LocalTessagingEngine(_ => {});
      return builder.Build();

      static IDependencyInjectionContainer TeventDatabaseReservation()
      {
         var reservationBuilder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         reservationBuilder.Registrar.RegisterMatrixDbPoolIfNeeded().RequireIntegrationTestTypeMappings();
         return reservationBuilder.Build();
      }
   }

   void ChangeStoredCreationTevent(Action<JsonObject> change)
   {
      using var connection = _teventDatabaseReservation!.RootResolver.Resolve<IDbPool>().GetDatabase(TeventDatabase).OpenConnection();

      using var read = connection.CreateCommand();
      read.CommandText = "SELECT InsertionOrder, Tevent FROM Tevent";
      long insertionOrder;
      JsonNode tevent;
      using(var reader = read.ExecuteReader())
      {
         reader.Read().Must().BeTrue();
         insertionOrder = reader.GetInt64(0);
         tevent = JsonNode.Parse(reader.GetString(1))!;
         reader.Read().Must().BeFalse();
      }

      change(tevent["Tevent"]!.AsObject());
      using var write = connection.CreateCommand();
      write.CommandText = "UPDATE Tevent SET Tevent = @tevent WHERE InsertionOrder = @insertionOrder";
      AddParameter(write, "@tevent", tevent.ToJsonString());
      AddParameter(write, "@insertionOrder", insertionOrder);
      write.ExecuteNonQuery().Must().Be(1);

      static void AddParameter(DbCommand command, string name, object value)
      {
         var parameter = command.CreateParameter();
         parameter.ParameterName = name;
         parameter.Value = value;
         command.Parameters.Add(parameter);
      }
   }

   protected override async Task DisposeAsyncInternal()
   {
      _folder.Dispose();
      if(_teventDatabaseReservation != null) await _teventDatabaseReservation.DisposeAsync();
   }
}
