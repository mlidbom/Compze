using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Sqlite.Wiring;
using Compze.Teventive.TeventStore.Wiring;
using Microsoft.Data.Sqlite;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Serialization;

public class When_a_taggregate_stores_a_union : UniversalTestBase
{
   const string AddressId = "61757900-fd80-45c1-8c31-e33e1db5ab01, 0";
   const string DepotId = "61757900-fd80-45c1-8c31-e33e1db5ab02, 0";
   readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("compze-union-");
   readonly EntityId _address = EntityId.New();
   readonly EntityId _depot = EntityId.New();
   static Serializer Writer => PCTSerializerAttribute.Serializer;
   static Serializer OtherReader => Writer == Serializer.Newtonsoft ? Serializer.SystemTextJson : Serializer.Newtonsoft;
   FileInfo TeventDatabase => new(Path.Combine(_folder.FullName, "tevents.sqlite"));

   [PCTSerializer] public void replay_refuses_a_creation_tevent_missing_the_union_its_constructor_restores()
   {
      using(var writer = TeventStore(Writer))
         writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.Resolve<ITaggregateStoreUpdater>().Add(Delivery.Book(_address, new CollectAtDepot())));
      using(var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = TeventDatabase.FullName, Pooling = false }.ToString()))
      {
         connection.Open();
         using var command = connection.CreateCommand();
         command.CommandText = "UPDATE Tevent SET Tevent = json_remove(Tevent, '$.Tevent.ShipTo') WHERE json_type(Tevent, '$.Tevent.ShipTo') = 'object'";
         command.ExecuteNonQuery().Must().Be(1);
      }

      using var reader = TeventStore(Writer);
      Invoking(() => reader.RootResolver.Resolve<ITaggregateStoreReader>().Get<Delivery>(_address))
        .Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo");
   }

   [PCTSerializer] public void replaying_tevents_in_the_other_serializer_restores_both_destinations()
   {
      using(var writer = TeventStore(Writer)) BookBoth(writer);
      using var reader = TeventStore(OtherReader);
      CheckBoth(reader);
   }

   [PCTSerializer] public void the_snapshot_files_hold_the_case_identity_and_value_and_the_other_serializer_restores_both()
   {
      using(var writer = Snapshots(Writer))
      {
         BookBoth(writer);
         var files = writer.RootResolver.Resolve<ITaggregateJsonFiles>();
         DestinationIn(files.PathOf<Delivery>(_address)).ToJsonString().Must().Be($$$"""{"$type":"{{{AddressId}}}","$value":{"Street":"High Street"}}""");
         DestinationIn(files.PathOf<Delivery>(_depot)).ToJsonString().Must().Be($$$"""{"$type":"{{{DepotId}}}","$value":{}}""");
      }

      using var reader = Snapshots(OtherReader);
      CheckBoth(reader);
   }

   [PCTSerializer] public void a_snapshot_using_the_identity_of_the_case_before_its_rename_restores_the_StreetAddress()
   {
      // The persisted contract of PostalAddress(string street), now StreetAddress with the same TypeId.
      var json = $$$"""{"Id":"{{{_address.Value}}}","ShipTo":{"$value":{"Street":"Old Road"},"$type":"{{{AddressId}}}"}}""";
      using var reader = Snapshots(Writer);
      var read = (Delivery)reader.RootResolver.Resolve<ITaggregateJsonFiles>().TaggregateFromFileText(typeof(Delivery), json);
      ((StreetAddress)read.ShipTo.Value).Street.Must().Be("Old Road");
   }

   [PCTSerializer] public void a_missing_member_or_an_invalid_case_envelope_is_refused_naming_the_snapshot_member()
   {
      using var reader = Snapshots(Writer);
      var files = reader.RootResolver.Resolve<ITaggregateJsonFiles>();
      Refuses($$$"""{"Id":"{{{_address.Value}}}"}""");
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
         Refuses($$$"""{"Id":"{{{_address.Value}}}","ShipTo":{{{envelope}}}}""");

      void Refuses(string json) =>
         Invoking(() => files.TaggregateFromFileText(typeof(Delivery), json)).Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo");
   }

   [PCTSerializer] public void an_unwritable_creation_tevent_leaves_no_committed_delivery()
   {
      using(var writer = TeventStore(Writer))
         Invoking(() => writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.Resolve<ITaggregateStoreUpdater>().Add(Delivery.Book(_address, default))))
           .Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo");
      using var reader = TeventStore(Writer);
      reader.RootResolver.Resolve<ITaggregateStoreReader>().TryGet<Delivery>(_address, out _).Must().BeFalse();
   }

   [PCTSerializer] public void an_unwritable_snapshot_leaves_no_delivery_for_a_fresh_store()
   {
      using(var writer = Snapshots(Writer))
         Invoking(() => writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.Resolve<ITaggregateStoreUpdater>().Add(Delivery.Book(_address, default))))
           .Must().Throw<Exception>().Which.Message.Must().Contain("ShipTo");
      using var reader = Snapshots(Writer);
      reader.RootResolver.Resolve<ITaggregateStoreReader>().TryGet<Delivery>(_address, out _).Must().BeFalse();
   }

   static JsonNode DestinationIn(string path) => JsonNode.Parse(File.ReadAllText(path))!["ShipTo"]!;

   void BookBoth(IDependencyInjectionContainer writer) => writer.ScopeFactory.ExecuteUnitOfWork(scope =>
   {
      var deliveries = scope.Resolve<ITaggregateStoreUpdater>();
      deliveries.Add(Delivery.Book(_address, new StreetAddress("High Street")));
      deliveries.Add(Delivery.Book(_depot, new CollectAtDepot()));
   });

   void CheckBoth(IDependencyInjectionContainer reader)
   {
      var deliveries = reader.RootResolver.Resolve<ITaggregateStoreReader>();
      deliveries.Get<Delivery>(_address).ShipTo.Value.Must().BeExactType<StreetAddress>().Actual.Street.Must().Be("High Street");
      deliveries.Get<Delivery>(_depot).ShipTo.Value.Must().BeExactType<CollectAtDepot>();
   }

   IDependencyInjectionContainer Snapshots(Serializer serializer)
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      var registrar = builder.Registrar.RequireIntegrationTestTypeMappings();
      if(serializer == Serializer.Newtonsoft) registrar.NewtonsoftTaggregateSnapshotSerializer();
      else registrar.SystemTextJsonTaggregateSnapshotSerializer();
      registrar.LocalTessagingEngine(_ => {}).MemoryImageStateStore(store => store.Taggregate(() => new Delivery())
         .StoredInJsonFiles(_folder, files => files.FolderOf<Delivery>("deliveries")));
      return builder.Build();
   }

   IDependencyInjectionContainer TeventStore(Serializer serializer)
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      var registrar = builder.Registrar.RequireIntegrationTestTypeMappings();
      if(serializer == Serializer.Newtonsoft) registrar.NewtonsoftTeventStoreSerializer();
      else registrar.SystemTextJsonTeventStoreSerializer();
      registrar.SqliteDomainDatabase(TeventDatabase).SqliteTeventStoreSqlLayer()
               .TeventStore(store => store.Taggregate<Delivery>()).LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   protected override Task DisposeAsyncInternal()
   {
      _folder.Delete(recursive: true);
      return Task.CompletedTask;
   }
}
