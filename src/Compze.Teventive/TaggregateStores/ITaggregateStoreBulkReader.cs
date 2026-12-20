namespace Compze.Teventive.TaggregateStores;

///<summary>Reads every taggregate of a class, besides what <see cref="ITaggregateStoreReader"/> reads, whichever store persists the class.</summary>
///<remarks>Reading every taggregate of a class is, for most stores, a scan of all they hold: the tevent store reads the creation tevent<br/>
/// of every history, and a store whose storage isn't all in memory reads all of it. So it has a reader of its own, and code that reads<br/>
/// everything says so in what it depends on, as code reading the document db does with its <c>IDocumentDbBulkReader</c>.</remarks>
public interface ITaggregateStoreBulkReader : ITaggregateStoreReader
{
   ///<summary>A reference to every <typeparamref name="TTaggregate"/> that the store persisting the class holds, in no particular order.</summary>
   ///<remarks><typeparamref name="TTaggregate"/> may be an interface or a base class: it reads a taggregate of every persisted class assignable to<br/>
   /// it, such as both the vocab and the sentence notes through an <c>INote</c> that the two classes implement. The persisted classes that are<br/>
   /// <typeparamref name="TTaggregate"/>s must all be persisted by one store, the one it queries.<br/>
   /// The memory image state store reads through any interface or base class. The tevent store does only when one class alone of those<br/>
   /// declared for it is a <typeparamref name="TTaggregate"/>, since a history doesn't say which class it is the history of.</remarks>
   ///<remarks>No order, because putting millions of taggregates in one would cost every call more than many callers spend on what they<br/>
   /// read. A caller that needs an order sorts the collection itself.</remarks>
   ///<remarks>The store as it was at the call. Inside a unit of work, the unit of work's view: the taggregates it has added are included,<br/>
   /// and those it has deleted are left out. Outside one, the committed taggregates. A reference loads nothing until it is read.<br/>
   /// Enumerate <see cref="ITaggregateReferenceCE.SelectExisting{TTaggregate}"/> on the returned references to skip taggregates deleted since the call.</remarks>
   IReadOnlyCollection<ITaggregateReference<TTaggregate>> GetAllReferences<TTaggregate>() where TTaggregate : class, ITaggregate;
}
