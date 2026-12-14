using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Contracts;
using Compze.Threading.Tasks;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>Coordinates the taggregate stores used by one unit of work. Its <see cref="Calls"/> guard begins with the first read or update.<br/>
/// At the first update it enlists in the transaction. It holds each store's <see cref="ITaggregateStoreSession"/> and dispatches the tevents their taggregates publish<br/>
/// through Tessaging's <see cref="ITaggregateTeventPublisher"/> as each publish cascade ends, so participation handlers run synchronously,<br/>
/// inside the transaction, and what they publish is dispatched as it's published. Just before an asynchronous unit of work commits, or<br/>
/// else when the transaction prepares, each session prepares its write, and when the transaction commits, each makes it.</summary>
///<remarks>A tevent reaches the handlers once its taggregate is at rest: its own cascade has ended and its invariants hold. A tevent<br/>
/// a handler publishes on the same taggregate goes out after those before it, in the order published.</remarks>
sealed class TaggregateUnitOfWork : VolatileTransactionParticipant
{
   readonly IUnitOfWorkResolver _unitOfWork;
   readonly Transaction _transaction;
   readonly Dictionary<ITaggregateStore, ITaggregateStoreSession> _sessions = new();
   readonly List<ITaggregateStoreSession> _sessionsThatBeganPreparing = [];
   bool _hasBegunPreparing;
   internal TaggregateStoreCalls Calls { get; } = new();

   ///<summary>Begins the taggregate unit of work of the ambient transaction, which <paramref name="unitOfWork"/> began.<br/>
   /// <paramref name="ended"/> runs when the transaction has completed.</summary>
   internal TaggregateUnitOfWork(IUnitOfWorkResolver unitOfWork, Action ended) : base(EnlistmentOptions.EnlistDuringPrepareRequired)
   {
      _unitOfWork = unitOfWork;
      _transaction = Transaction.Current._assert().NotNull();
      //Completion comes after the commit or rollback notification, so the next unit of work to take a lock finds the committed instance.
      _transaction.TransactionCompleted += (_, _) =>
      {
         ended();
         Calls.CompleteWhenIdle(() =>
         {
            foreach(var session in _sessions.Values) session.Complete();
         });
      };
   }

   ///<summary>The session of <paramref name="store"/> in this unit of work, if the unit of work has needed the store yet.</summary>
   internal ITaggregateStoreSession? ExistingSessionOf(ITaggregateStore store) => _sessions.GetValueOrDefault(store);

   ///<summary>The session of <paramref name="store"/> in this unit of work, begun now if the unit of work hasn't needed the store yet.</summary>
   internal ITaggregateStoreSession SessionOf(ITaggregateStore store)
   {
      AssertHasNotPrepared();
      if(_sessions.TryGetValue(store, out var session)) return session;
      //A read participates in the call guard. The transaction enlists the stores in their original prepare order, at the first update.
      if(_sessions.Count == 0) EnsureEnlistedInAnyAmbientTransaction();
      session = store.NewSession(this);
      _sessions.Add(store, session);
      return session;
   }

   ///<summary>Publishes a tevent that a taggregate of this unit of work published, synchronously, as the taggregate did: its<br/>
   /// participation handlers run on the calling thread, which runs only handlers registered in their synchronous form, and an<br/>
   /// exactly-once tevent's outbox rows are written by synchronous commands, in the unit of work's transaction.</summary>
   ///<remarks>It publishes through <see cref="ITaggregateTeventPublisher"/>, since <see cref="IUnitOfWorkTeventPublisher"/> refuses a<br/>
   /// taggregate's tevent: the publication is the same.</remarks>
   internal void Dispatch(ITaggregateTevent<ITaggregateTevent> tevent)
   {
      AssertHasNotPrepared();
      _unitOfWork.Resolve<ITaggregateTeventPublisher>().Publish(tevent);
   }

   ///<summary>Rolls the unit of work back now, since its caller cancelled a get for update, <paramref name="cancelled"/>: whatever the<br/>
   /// code that called does next, the unit of work commits nothing. After a cancelled command, what a database's transaction can still<br/>
   /// do differs between databases: PostgreSQL's fails every later command and rolls back at its commit; SQL Server's and MySQL's go on.<br/>
   /// So the unit of work rolls back in every store and database alike, and releases the locks it holds at once.</summary>
   internal void RollBackAfter(OperationCanceledException cancelled) => _transaction.Rollback(cancelled);

   internal void AssertHasNotPrepared() =>
      State.Assert(!_hasBegunPreparing, () => "This unit of work has prepared to commit its taggregates, so it changes no taggregate any more.");

   ///<summary>As it enlists, to prepare the sessions' writes as the transaction prepares, registers preparing them asynchronously before,<br/>
   /// as <see cref="AsyncWorkBeforeCommit"/>, for an asynchronous unit of work.</summary>
   protected override void OnEnlist() => AsyncWorkBeforeCommit.Register(_transaction, PrepareAsync);

   ///<summary>Prepares what of the sessions' writes their stores can prepare asynchronously, just before an asynchronous unit of work<br/>
   /// commits, so that its caller's thread isn't held through those writes: callers awaiting several units of work together have them<br/>
   /// run together. In the order the transaction would prepare them, among the work its other participants registered: the order they<br/>
   /// enlisted in. The locks a write takes, such as a database's on the rows, are then taken here, and held through the commit.</summary>
   async Task PrepareAsync()
   {
      using var preparing = Calls.TryBeginPreparingAsynchronously();
      if(preparing == null) return;
      foreach(var session in BeginPreparing()) await session.PrepareAsync().caf();
   }

   ///<summary>Prepares the sessions' writes as the transaction prepares: what of them wasn't prepared asynchronously before.</summary>
   protected override void OnPrepare()
   {
      using var preparing = Calls.BeginPrepare();
      foreach(var session in _hasBegunPreparing ? _sessionsThatBeganPreparing : BeginPreparing()) session.Prepare();
   }

   ///<summary>Begins preparing every session's write, once no publish has failed: from now on the unit of work changes no taggregate.</summary>
   IReadOnlyList<ITaggregateStoreSession> BeginPreparing()
   {
      AssertNoPublishHasFailed();
      _hasBegunPreparing = true;
      _sessionsThatBeganPreparing.AddRange(_sessions.Values);
      return _sessionsThatBeganPreparing;
   }

   void AssertNoPublishHasFailed()
   {
      foreach(var session in _sessions.Values) session.AssertNoPublishHasFailed();
   }

   protected override void OnCommit()
   {
      foreach(var session in _sessionsThatBeganPreparing) session.Commit();
   }

   protected override void OnInDoubt()
   {
      foreach(var session in _sessionsThatBeganPreparing) session.InDoubt();
   }

   ///<summary>Rolls back the sessions that began preparing, once the asynchronous prepare, if under way, has ended: the transaction can<br/>
   /// roll back meanwhile, as at its timeout, and a session rolls back the write it prepared.</summary>
   protected override void OnRollback() => Calls.WhenIdle(() =>
   {
      foreach(var session in _sessionsThatBeganPreparing) session.Rollback();
   });
}
