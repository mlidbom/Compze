using Compze.Internals.Contracts;
using Compze.Serialization.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Testing;
using Compze.Teventive._internal;
using Compze.Teventive.Taggregates.Tevents;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.Tessaging.Testing;

///<summary>Serialization samples of the exactly-once tevents that taggregates publish, as an exactly-once endpoint stores them.</summary>
public static class SerializationSamplesTaggregateTeventExtensions
{
   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="tevent"/>, an <see cref="IExactlyOnceTevent"/> that a <typeparamref name="TTaggregate"/> publishes, as an endpoint's<br/>
      /// inbox and outbox store it: with the taggregate's id, version and time that publishing gives it, wrapped as that taggregate class<br/>
      /// wraps the tevents it publishes.</summary>
      ///<exception cref="ArgumentException"><paramref name="tevent"/> is no <see cref="IExactlyOnceTevent"/>, so no endpoint stores it.</exception>
      public ISerializationSamples Tessage<TTaggregate>(ITaggregateTevent tevent) where TTaggregate : ITaggregate
      {
         Argument.NotNull(tevent);
         Argument.Assert(tevent is IExactlyOnceTevent, $"{tevent.GetType().FullName} is no {nameof(IExactlyOnceTevent)}, so no endpoint stores it, and it needs no sample.");
         return @this.Tessage((IPublisherTevent<IExactlyOnceTevent>)TaggregateTeventWrapper.WrapAsPublished(typeof(TTaggregate), tevent));
      }
   }
}
