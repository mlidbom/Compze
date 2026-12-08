using Compze.Internals.SystemCE.ReactiveCE;
using Compze.Teventive;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Infrastructure.Teventive;

///<summary>The tevents a taggregate hands out on its <see cref="ITaggregate.TeventStream"/> from the moment this begins following it,<br/>
/// in the order published, each inside its publisher's wrapper tevent: what a specification of a taggregate in no store reads the<br/>
/// taggregate's history from, as a store would. To have the tevent that creates the taggregate, begin following the new, empty<br/>
/// instance before it publishes it. It follows the taggregate for as long as the taggregate lives.</summary>
public sealed class TeventsPublishedBy
{
   readonly List<ITaggregateTevent<ITaggregateTevent>> _tevents = [];
   int _taken;

   public TeventsPublishedBy(ITaggregate taggregate) => _ = taggregate.TeventStream.Subscribe(_tevents.Add);

   ///<summary>Every tevent handed out since this began following the taggregate.</summary>
   public IReadOnlyList<ITaggregateTevent<ITaggregateTevent>> All => _tevents;

   ///<summary>The tevents handed out since the last call, or since this began following the taggregate.</summary>
   public IReadOnlyList<ITaggregateTevent<ITaggregateTevent>> TakeTheNewOnes()
   {
      List<ITaggregateTevent<ITaggregateTevent>> taken = [.._tevents.Skip(_taken)];
      _taken = _tevents.Count;
      return taken;
   }
}
