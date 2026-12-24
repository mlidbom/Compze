using Compze.Serialization.Testing;
using Compze.DocumentDb.Testing._private;
using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.DocumentDb.Testing;

///<summary>Serialization samples of the documents that a document db stores.</summary>
public static class SerializationSamplesDocumentDbExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares a document db. No class says that its instances are documents, so none is required to have a value listed: list one of<br/>
      /// each class you store.</summary>
      public ISampledStoresBuilder DocumentDb() => @this.Add(SampledDocumentDb.Instance);
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="document"/> as the document db stores it.</summary>
      public ISerializationSamples Document(object document)
      {
         Argument.NotNull(document);
         var type = document.GetType();
         return @this.Add(SampledDocumentDb.Instance, SampleValue.IdentifiedByType(document, storedType: type, storedClass: type, identifyingType: type));
      }
   }
}
