using Compze.Abstractions;

namespace Compze.Teventive.TaggregateStores;

///<summary>Reads taggregates through references that may outlive them.</summary>
public static class ITaggregateReferenceCE
{
   extension<TTaggregate>(ITaggregateReference<TTaggregate> @this) where TTaggregate : class, ITaggregate
   {
      ///<summary>The taggregate now, as <see cref="ITaggregateReference{TTaggregate}.Current"/> reads it,
      /// or <see cref="Option{T}.None"/> when no store holds it.</summary>
      public Option<TTaggregate> CurrentIfPresent
      {
         //review-naming: CurrentIfPresent reads Current when the taggregate still exists.
         get => @this.CurrentOrNull is {} taggregate ? taggregate : Option.None;
      }
   }

   extension<TTaggregate>(IEnumerable<ITaggregateReference<TTaggregate>> @this) where TTaggregate : class, ITaggregate
   {
      ///<summary>Reads each reference as it is enumerated and yields its taggregate if still present.
      /// Each read sees the same state as <see cref="ITaggregateReference{TTaggregate}.Current"/>.</summary>
      public IEnumerable<TTaggregate> StillPresent()
      {
         //review-naming: StillPresent reads the taggregates that still exist when their references are reached.
         foreach(var reference in @this)
         {
            if(reference.CurrentOrNull is {} taggregate) yield return taggregate;
         }
      }
   }
}
