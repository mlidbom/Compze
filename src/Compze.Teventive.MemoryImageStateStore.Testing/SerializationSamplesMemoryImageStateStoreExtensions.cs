using Compze.Serialization.Testing;
using Compze.Teventive.MemoryImageStateStore.Testing._private;
using Compze.Teventive.Taggregates;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.MemoryImageStateStore.Testing;

///<summary>Serialization samples of the snapshots that a memory image state store persists.</summary>
public static class SerializationSamplesMemoryImageStateStoreExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares a memory image state store, in JSON files or in a database. It persists the taggregates that are<br/>
      /// <see cref="ISnapshotable{TSelf,TSnapshot}"/>.</summary>
      public ISampledStoresBuilder MemoryImageStateStore() => @this.Add(SampledMemoryImageStateStore.Instance);
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="snapshot"/>, a snapshot of a <typeparamref name="TTaggregate"/>, as a memory image state store persists it,<br/>
      /// among the samples of the class, which are known by the class's <see cref="TypeId"/>: renaming or moving the class changes nothing.<br/>
      /// Its sample files are named by the class's name, which is only for reading them.</summary>
      ///<remarks>The class needs a mapping in the type map, in an assembly declared to it through the <c>declareTypes</c> of<br/>
      /// <see cref="ISerializationSamples.FromFolder(string,Func{TypeMapBuilder,TypeMapBuilder},Action{ISampledStoresBuilder},string)"/>: listing the<br/>
      /// snapshot of a class it has no <see cref="TypeId"/> for throws, naming the class. The samples of a class are read as the snapshot type<br/>
      /// the class has when they are read, whatever its type had when they were written.</remarks>
      public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(TSnapshot snapshot)
         where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
         where TSnapshot : notnull =>
         @this.Add(SampledMemoryImageStateStore.Instance, SampleValue.IdentifiedByType(snapshot, storedType: typeof(TSnapshot), storedClass: typeof(TTaggregate), identifyingType: typeof(TTaggregate)));

      ///<summary>Lists <paramref name="snapshot"/>, a snapshot of a <typeparamref name="TTaggregate"/>, as a memory image state store persists it,<br/>
      /// among the samples of the class it calls <paramref name="storedAs"/>: a name of the class's own that outlives renaming it, such as the<br/>
      /// folder <c>TaggregateFilesBuilder.UseFolder</c> gives the class. Without a name, the samples are known by the class's <see cref="TypeId"/>.</summary>
      ///<remarks>The samples of a class are known by that name: they are read as the snapshot type the class has when they are read, whatever<br/>
      /// its type had when they were written.</remarks>
      public ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
         where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
         where TSnapshot : notnull =>
         @this.Add(SampledMemoryImageStateStore.Instance, SampleValue.IdentifiedByName(snapshot, storedType: typeof(TSnapshot), storedClass: typeof(TTaggregate), storedAs));
   }
}
