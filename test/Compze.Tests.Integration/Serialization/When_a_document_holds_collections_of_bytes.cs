using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using Compze.Must;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Sql.DocumentDb;

namespace Compze.Tests.Integration.Serialization;

public class When_a_document_holds_collections_of_bytes
{
   internal sealed class Document
   {
      public required ImmutableValueEqualityList<byte> ValueEqualityList { get; init; }
      public required ReadOnlyCollection<byte> Collection { get; init; }
      public required ReadOnlyObservableCollection<byte> ObservableCollection { get; init; }
      public required ReadOnlySet<byte> Set { get; init; }
      public required ReadOnlyDictionary<string, byte> Dictionary { get; init; }
      public required ConcurrentBag<byte> Bag { get; init; }
      public required Stack<byte> Stack { get; init; }
      public required ImmutableStack<byte> ImmutableStack { get; init; }
      public required ConcurrentStack<byte> ConcurrentStack { get; init; }
      public required ReadOnlyCollection<byte> Empty { get; init; }
      public required ReadOnlyCollection<byte>? Missing { get; init; }
   }

   [PCT] public void each_collection_reads_back_with_its_bytes_and_each_stack_with_the_last_byte_pushed_on_top()
   {
      byte[] bytes = [0, 42, 255];
      byte[] topFirst = [255, 42, 0];
      byte[] sortedBag = [0, 42, 42, 255];
      var document = new Document
                     {
                        ValueEqualityList = [..bytes],
                        Collection = bytes.AsReadOnly(),
                        ObservableCollection = new([..bytes]),
                        Set = new(bytes.ToHashSet()),
                        Dictionary = new Dictionary<string, byte> { ["first"] = 0, ["last"] = 255 }.AsReadOnly(),
                        Bag = [..bytes, 42],
                        Stack = new(bytes),
                        ImmutableStack = ImmutableStack.CreateRange(bytes),
                        ConcurrentStack = new(bytes),
                        Empty = ReadOnlyCollection<byte>.Empty,
                        Missing = null
                     };

      DocumentRoundTrip.StoreAndRead(document, read =>
      {
         read.ValueEqualityList.Must().SequenceEqual(bytes);
         read.Collection.Must().SequenceEqual(bytes);
         read.ObservableCollection.Must().SequenceEqual(bytes);
         read.Set.SetEquals(bytes).Must().BeTrue();
         read.Dictionary.Must().Satisfy(it => it.Count == 2 && it["first"] == 0 && it["last"] == 255);
         read.Bag.Order().Must().SequenceEqual(sortedBag);
         read.Stack.Must().SequenceEqual(topFirst);
         read.ImmutableStack.Must().SequenceEqual(topFirst);
         read.ConcurrentStack.Must().SequenceEqual(topFirst);
         read.Empty.Count.Must().Be(0);
         read.Missing.Must().BeNull();
      });
   }
}
