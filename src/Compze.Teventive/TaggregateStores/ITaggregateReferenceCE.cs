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
}
