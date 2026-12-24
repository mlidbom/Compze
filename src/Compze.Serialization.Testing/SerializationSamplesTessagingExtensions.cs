using Compze.Serialization.Testing._private.Stores;
using Compze.Tessaging.TessageTypes;
using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.Testing;

///<summary>Serialization samples of the tessages that an exactly-once endpoint stores.</summary>
public static class SerializationSamplesTessagingExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares the inbox and the outbox of an exactly-once endpoint. They store the <see cref="IAtLeastOnceTessage"/>s, which every<br/>
      /// <see cref="IExactlyOnceTessage"/> is too.</summary>
      public ISampledStoresBuilder Tessaging() => @this.Add(SampledTessaging.Instance);
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="tessage"/>, such as an <see cref="IExactlyOnceTevent"/> or an <see cref="IAtLeastOnceTommand"/>, as an<br/>
      /// endpoint's inbox and outbox store it.</summary>
      public ISerializationSamples Tessage(IAtLeastOnceTessage tessage)
      {
         Argument.NotNull(tessage);
         var type = tessage.GetType();
         return @this.Add(SampledTessaging.Instance, SampleValue.IdentifiedByType(tessage, storedType: type, storedClass: type, identifyingType: type));
      }
   }
}
