using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.StoredFormats.Specifications.DividedSamplesDesign;

//What each store's testing package adds: one method that declares the store, and one that lists a value of it. Each package also has the
//store's ISampledStore, internal, which uses that store's internal serializer. So each grant of internals stays within one fproj.

///<summary>In the package Compze.Teventive.MemoryImageStateStore.Testing.</summary>
static class SerializationSamplesMemoryImageStateStoreExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares a memory image state store. It persists the taggregates that are <see cref="ISnapshotable{TSelf,TSnapshot}"/>.</summary>
      internal ISampledStoresBuilder MemoryImageStateStore() => throw new NotImplementedException();
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists a snapshot whose class is known by its type id.</summary>
      internal ISerializationSamples Snapshot<TTaggregate, TSnapshot>(TSnapshot snapshot)
         where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
         where TSnapshot : notnull => throw new NotImplementedException();

      ///<summary>Lists a snapshot whose class is known by <paramref name="storedAs"/>, such as its folder.</summary>
      internal ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
         where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
         where TSnapshot : notnull => throw new NotImplementedException();
   }
}

///<summary>In the package Compze.Teventive.TeventStore.Testing.</summary>
static class SerializationSamplesTeventStoreExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares a tevent store. It persists the <see cref="ITaggregateTeventWithIdentity"/>s.</summary>
      internal ISampledStoresBuilder TeventStore() => throw new NotImplementedException();
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists a tevent, wrapped as a <typeparamref name="TTaggregate"/> wraps the tevents it publishes.</summary>
      internal ISerializationSamples Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent) where TTaggregate : ITaggregate => throw new NotImplementedException();
   }
}

///<summary>In the package Compze.Tessaging.Testing.</summary>
static class SerializationSamplesTessagingExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares an exactly-once endpoint's inbox and outbox. They store the <see cref="IAtLeastOnceTessage"/>s, which every<br/>
      /// <see cref="IExactlyOnceTessage"/> is too.</summary>
      internal ISampledStoresBuilder Tessaging() => throw new NotImplementedException();
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists a tessage, as an endpoint's inbox and outbox store it.</summary>
      internal ISerializationSamples Tessage(IAtLeastOnceTessage tessage) => throw new NotImplementedException();
   }
}

///<summary>In the package Compze.DocumentDb.Testing.</summary>
static class SerializationSamplesDocumentDbExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares a document db. No class says that it is a document, so no class is required to have a value listed, as today.</summary>
      internal ISampledStoresBuilder DocumentDb() => throw new NotImplementedException();
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists a document, as the document db stores it.</summary>
      internal ISerializationSamples Document(object document) => throw new NotImplementedException();
   }
}
