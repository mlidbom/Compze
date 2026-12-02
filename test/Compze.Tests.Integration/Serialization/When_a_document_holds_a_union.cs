using Compze.DependencyInjection;
using Compze.Must;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Runtime.CompilerServices;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Sql.DocumentDb;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Serialization;

public class When_a_document_holds_a_union
{
   internal union QuantityOrText(int, string) : IDestination;
   internal sealed class Box<T>(T item) { public T Item { get; } = item; }
   internal union Contents(QuantityOrText, Box<StreetAddress>, List<int>, JsonElement);

   [Union] internal sealed class DestinationByReference : IUnion
   {
      public DestinationByReference(StreetAddress address) => Value = address;
      public DestinationByReference(CollectAtDepot depot) => Value = depot;
      public object Value { get; }
   }

   internal sealed class Manifest
   {
      public Destination ShipTo { get; init; } = new CollectAtDepot();
      public Contents[] Contents { get; init; } = [];
      [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
      public Destination ReturnTo { get; init; } = new CollectAtDepot();
      public object? Untyped { get; init; }
      public IDestination? BehindAnInterface { get; init; }
      public DestinationByReference? ForwardTo { get; init; } = new(new CollectAtDepot());
   }

   [PCTSerializer] public void a_null_reference_union_round_trips_as_null() =>
      DocumentStoredByEitherSerializer.StoreAndRead(new Manifest { ForwardTo = null }, read => read.ForwardTo.Must().BeNull());

   [PCTSerializer] public void an_inline_JSON_case_keeps_its_own_type_member_and_number_precision()
   {
      const string json = """{"$type":"consumer data","reading":1.234567890123456789012345678901e+32}""";
      DocumentStoredByEitherSerializer.StoreAndRead(new Manifest { Contents = [JsonElement.Parse(json)] }, read =>
      {
         var element = read.Contents.Single().Value.Must().BeExactType<JsonElement>().Actual;
         element.GetProperty("$type").GetString().Must().Be("consumer data");
         element.GetProperty("reading").GetRawText().Must().Be("1.234567890123456789012345678901e+32");
      });
   }

   [PCTSerializer] public void either_reader_restores_each_case_from_the_other_writers_document()
   {
      var manifest = new Manifest
                     {
                        ShipTo = new StreetAddress("High Street"),
                        Contents = [new QuantityOrText(42), new QuantityOrText("2030-01-02T03:04:05.000+01:00"),
                                    new Box<StreetAddress>(new StreetAddress("Station Road")), new List<int> { 2, 3 }]
                     };
      DocumentStoredByEitherSerializer.StoreAndRead(manifest, read =>
      {
         ((StreetAddress)read.ShipTo.Value).Street.Must().Be("High Street");
         read.Contents[0].Value.Must().BeExactType<QuantityOrText>().Actual.Value.Must().Be(42);
         read.Contents[1].Value.Must().BeExactType<QuantityOrText>().Actual.Value.Must().Be("2030-01-02T03:04:05.000+01:00");
         read.Contents[2].Value.Must().BeExactType<Box<StreetAddress>>().Actual.Item.Street.Must().Be("Station Road");
         read.Contents[3].Value.Must().BeExactType<List<int>>().Actual.Must().SequenceEqual([2, 3]);
      });
   }

   [PCTSerializer] public void no_active_case_is_refused_before_commit() =>
      Refused(new Manifest { ShipTo = default }, "ShipTo", "no active case");

   [PCTSerializer] public void the_concrete_type_id_restores_a_value_accepted_by_one_interface_case() =>
      DocumentStoredByEitherSerializer.StoreAndRead(new Manifest { ShipTo = new Destination(new PostalRoute("NW")) },
         read => read.ShipTo.Value.Must().BeExactType<PostalRoute>().Actual.Code.Must().Be("NW"));

   [PCTSerializer] public void omitting_default_values_cannot_commit_a_document_with_a_missing_union() =>
      Refused(new Manifest { ReturnTo = default }, "ReturnTo", "no active case");

   [PCTSerializer] public void an_empty_inner_union_is_refused_naming_the_collection_member_and_its_case_payload() =>
      Refused(new Manifest { Contents = [new QuantityOrText(7), new Contents(default(QuantityOrText))] }, "Contents", ".$value");

   [PCTSerializer] public void an_unmapped_case_is_refused_before_commit_naming_the_type_to_map() =>
      Refused(new Manifest { ShipTo = new UnmappedAddress() }, "ShipTo", nameof(UnmappedAddress));

   [PCTSerializer] public void two_cases_accepting_the_same_value_are_refused_before_commit() =>
      Refused(new Manifest { ShipTo = new Destination((IDomesticRoute)new CrossBorderRoute()) }, "ShipTo", nameof(IInternationalRoute));

   [PCTSerializer] public void a_union_boxed_as_object_is_refused_before_commit() =>
      Refused(new Manifest { Untyped = new Destination(new CollectAtDepot()) }, "Untyped", "union");

   [PCTSerializer] public void a_union_boxed_as_an_interface_is_refused_before_commit() =>
      Refused(new Manifest { BehindAnInterface = new Destination(new CollectAtDepot()) }, "BehindAnInterface", "union");

   [PCTSerializer] public void mapping_the_boxed_union_itself_still_cannot_store_it_behind_an_interface() =>
      Refused(new Manifest { BehindAnInterface = new QuantityOrText(3) }, "BehindAnInterface", "union");

   static void Refused(Manifest manifest, string member, string reason)
   {
      var key = Guid.NewGuid();
      using var root = DocumentStoredByEitherSerializer.Root();
      using(var writer = DocumentStoredByEitherSerializer.Documents(root, PCTSerializerAttribute.Serializer))
         Invoking(() => writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, manifest)))
           .Must().Throw<Exception>().Which.Message.Must().Contain(member).Contain(reason);
      using var reader = DocumentStoredByEitherSerializer.Documents(root, PCTSerializerAttribute.Serializer);
      reader.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet<Manifest>(key, out _)).Must().BeFalse();
   }
}
