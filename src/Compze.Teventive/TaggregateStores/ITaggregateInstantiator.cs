namespace Compze.Teventive.TaggregateStores;

///<summary>Builds new, empty taggregates, each class as the one declaration of it says: the declaration made where the store that<br/>
/// keeps the class is composed. The stores build every instance through it, the new ones and those they restore.</summary>
///<remarks>Resolve it from the container to build a taggregate that goes into no store, such as in a test of a taggregate's own<br/>
/// logic: it builds the taggregate as its store would, touching no database.</remarks>
public interface ITaggregateInstantiator
{
   //review-naming: ITaggregateInstantiator, Magnus's name in the design, and its Create<TTaggregate>(), as ITaggregateStoreUpdater.Create
   //   (compze-clock-is-timeprovider, 2026-12-08).

   ///<summary>A new, empty <typeparamref name="TTaggregate"/>, built as its declaration says. It has published nothing, so it has no id<br/>
   /// until it publishes the tevent that creates it.</summary>
   TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate;
}
