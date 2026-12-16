using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Sql.DocumentDb;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Serialization;

public class When_a_document_holds_bytes_behind_sequence_interfaces
{
   internal sealed class Document
   {
      internal static Document Holding<TBytes>(TBytes bytes) where TBytes : IReadOnlyList<byte>, IList<byte> =>
         new()
         {
            ReadOnlyList = bytes,
            ReadOnlyCollection = bytes,
            Enumerable = bytes,
            List = bytes,
            Collection = bytes
         };

      public required IReadOnlyList<byte> ReadOnlyList { get; init; }
      public required IReadOnlyCollection<byte> ReadOnlyCollection { get; init; }
      public required IEnumerable<byte> Enumerable { get; init; }
      public required IList<byte> List { get; init; }
      public required ICollection<byte> Collection { get; init; }
   }

   [PCT] public void the_empty_byte_array_reads_back_as_an_empty_list() =>
      ReadsBackAsLists(Document.Holding<byte[]>([]), []);

   [PCT] public void a_list_reads_back_as_a_list_of_its_bytes() =>
      ReadsBackAsLists(Document.Holding<List<byte>>([0, 42, 255]), [0, 42, 255]);

   [PCT] public void a_non_empty_byte_array_is_refused_on_write_because_its_type_would_be_lost() =>
      Invoking(() => DocumentRoundTrip.Store(Document.Holding<byte[]>([0, 255])))
        .Must().Throw<Exception>().Which.Message.Must().Contain("no room for the $type").Contain("Byte[]");

   static void ReadsBackAsLists(Document document, byte[] bytes)
   {
      DocumentRoundTrip.StoreAndRead(document, read =>
      {
         MustBeAListOfTheBytes(read.ReadOnlyList);
         MustBeAListOfTheBytes(read.ReadOnlyCollection);
         MustBeAListOfTheBytes(read.Enumerable);
         MustBeAListOfTheBytes(read.List);
         MustBeAListOfTheBytes(read.Collection);
      });

      void MustBeAListOfTheBytes(IEnumerable<byte> items) => items.Must().BeExactType<List<byte>>().Actual.Must().SequenceEqual(bytes);
   }
}
