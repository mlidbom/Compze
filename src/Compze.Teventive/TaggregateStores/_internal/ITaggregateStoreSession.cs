using Compze.Abstractions;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>One store's part of a <see cref="TaggregateUnitOfWork"/>: the taggregates of that store the unit of work changes, and<br/>
/// what the store writes when the unit of work commits. The tevents its taggregates publish go to the unit of work, with<br/>
/// <see cref="TaggregateUnitOfWork.Dispatch"/>, which dispatches them. A taggregate that publishes an<br/>
/// <see cref="Taggregates.Tevents.ITaggregateDeletedTevent"/> is deleted: the session no longer finds it, fails a tevent published<br/>
/// on it after that one, and takes it out of the store when the unit of work commits.</summary>
interface ITaggregateStoreSession
{
   ///<summary>What <see cref="ITaggregateStoreUpdater.GetForUpdate{TTaggregate}"/> and <see cref="ITaggregateStoreUpdater.TryGetForUpdate{TTaggregate}"/><br/>
   /// find, for the taggregates of this store.</summary>
   ///<remarks><paramref name="cancellationToken"/> ends a wait for the taggregate's lock with an <see cref="OperationCanceledException"/>.</remarks>
   TaggregateLookup<TTaggregate> LookupForUpdate<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate;

   ///<summary>As <see cref="LookupForUpdate{TTaggregate}"/>, without blocking a thread while another unit of work holds the taggregate. See<br/>
   /// <see cref="ITaggregateStoreUpdater.GetForUpdateAsync{TTaggregate}"/>.</summary>
   Task<TaggregateLookup<TTaggregate>> LookupForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate;

   ///<summary>As <see cref="ITaggregateStoreUpdater.Create{TTaggregate}"/>, for a class this store persists.</summary>
   TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate;

   ///<summary>Throws if a publish has failed on a taggregate of this session, whose state then can't be trusted: the unit of work<br/>
   /// rolls back, even if the code that published caught the exception.</summary>
   void AssertNoPublicationFailures();

   ///<summary>Prepares this session's write as the transaction prepares, once every tevent of the unit of work is dispatched: what of it<br/>
   /// <see cref="PrepareAsync"/> didn't. Everything that can fail is done in the two, so that <see cref="Commit"/> can't.</summary>
   void Prepare();

   ///<summary>Prepares what of this session's write the store can prepare before the transaction prepares, without blocking a thread while it<br/>
   /// writes: called just before an asynchronous unit of work commits, before <see cref="Prepare"/>. The transaction can roll back<br/>
   /// meanwhile, as at its timeout, so only a write that the rollback undoes, such as one in a database the transaction holds, is<br/>
   /// prepared here. By default nothing is.</summary>
   Task PrepareAsync() => Task.CompletedTask;

   ///<summary>Makes the prepared write, and the unit of work's taggregates the committed ones. Must not fail.</summary>
   void Commit();

   ///<summary>Discards what the unit of work did in this store.</summary>
   void Rollback();

   ///<summary>The transaction manager could not establish whether the prepared write committed. Called before transaction completion releases the locks.</summary>
   void InDoubt() {}

   ///<summary>The unit of work has completed: releases what it held, such as the taggregates' locks.</summary>
   void Complete();
}
