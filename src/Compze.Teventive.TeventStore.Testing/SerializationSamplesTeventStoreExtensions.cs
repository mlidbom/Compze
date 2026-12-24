using Compze.Serialization.Testing;
using Compze.Teventive.TeventStore.Testing._private;
using Compze.Teventive;
using Compze.Teventive._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.TeventStore.Testing;

///<summary>Serialization samples of the tevents that a tevent store persists.</summary>
public static class SerializationSamplesTeventStoreExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      ///<summary>Declares a tevent store. It persists the <see cref="ITaggregateTeventWithIdentity"/>s.</summary>
      public ISampledStoresBuilder TeventStore() => @this.Add(SampledTeventStore.Instance);
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="tevent"/>, a tevent a <typeparamref name="TTaggregate"/> publishes, as the tevent store persists it: wrapped<br/>
      /// as that taggregate class wraps the tevents it publishes.</summary>
      public ISerializationSamples Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent) where TTaggregate : ITaggregate
      {
         Argument.NotNull(tevent);
         var wrapped = TaggregateTeventWrapper.Wrap(typeof(TTaggregate), tevent);
         return @this.Add(SampledTeventStore.Instance, SampleValue.IdentifiedByType(wrapped, storedType: wrapped.GetType(), storedClass: tevent.GetType(), identifyingType: wrapped.GetType()));
      }
   }
}
