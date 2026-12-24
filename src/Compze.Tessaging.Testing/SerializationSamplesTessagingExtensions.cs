using Compze.Serialization.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Testing._private;
using Compze.Tessaging.TessageTypes;
using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Tessaging.Testing;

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
      ///<summary>Lists <paramref name="tessage"/> as an endpoint's inbox and outbox store it: an <see cref="IAtLeastOnceTommand"/> as it is, and<br/>
      /// an <see cref="IExactlyOnceTevent"/> in the <see cref="PublisherTevent{TTevent}"/> that publishing it wraps it in.</summary>
      ///<remarks>A publisher that wraps its tevents itself, as a taggregate does, has them stored in its own wrapper, so list each of them in<br/>
      /// that wrapper.</remarks>
      public ISerializationSamples Tessage(IAtLeastOnceTessage tessage)
      {
         Argument.NotNull(tessage);
         if(tessage is IExactlyOnceTevent tevent) return @this.Tessage(PublisherTevent.WrapTevent(tevent));

         var type = tessage.GetType();
         return @this.Add(SampledTessaging.Instance, SampleValue.IdentifiedByType(tessage, storedType: type, storedClass: type, identifyingType: type));
      }

      ///<summary>Lists the tevent that <paramref name="wrappedTevent"/> wraps as an endpoint's inbox and outbox store it: in that wrapper, its<br/>
      /// publisher's own.</summary>
      public ISerializationSamples Tessage(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
      {
         Argument.NotNull(wrappedTevent);
         var wrapperType = wrappedTevent.GetType();
         return @this.Add(SampledTessaging.Instance, SampleValue.IdentifiedByType(wrappedTevent, storedType: wrapperType, storedClass: wrappedTevent.Tevent.GetType(), identifyingType: wrapperType));
      }
   }
}
