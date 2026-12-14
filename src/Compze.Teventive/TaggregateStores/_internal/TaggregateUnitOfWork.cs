using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Contracts;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>Coordinates the taggregate stores used by one unit of work. Its <see cref="Calls"/> guard begins with the first read or update.<br/>
/// At the first update it enlists in the transaction. It holds each store's <see cref="ITaggregateStoreSession"/> and dispatches the tevents their taggregates publish<br/>
/// through Tessaging's <see cref="ITaggregateTeventPublisher"/> as each publish cascade ends, so participation handlers run synchronously,<br/>
/// inside the transaction, and what they publish is dispatched as it's published. When the transaction prepares, each session<br/>
/// prepares its write, and when the transaction commits, each makes it.</summary>
///<remarks>A tevent reaches the handlers once its taggregate is at rest: its own cascade has ended and its invariants hold. A tevent<br/>
/// a handler publishes on the same taggregate goes out after those before it, in the order published.</remarks>
sealed class TaggregateUnitOfWork : VolatileTransactionParticipant
{
   readonly IUnitOfWorkResolver _unitOfWork;
   readonly Transaction _transaction;
   readonly Dictionary<ITaggregateStore, ITaggregateStoreSession> _sessions = new();
   readonly List<ITaggregateStoreSession> _sessionsThatBeganPreparing = [];
   bool _hasPrepared;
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
      State.Assert(!_hasPrepared, () => "This unit of work has prepared to commit its taggregates, so it changes no taggregate any more.");

   protected override void OnPrepare()
   {
      //todo: The sessions write as the unit of work prepares: synchronously, on the thread that commits. So an asynchronous unit of
      //   work that saves taggregates holds its caller's thread through those writes, and callers that await several such units of
      //   work together get them one after another. Registering the writes as AsyncWorkBeforeCommit, as Compze.Tessaging's outbox
      //   registers its own, and writing here only what is left, would make them asynchronous (queued by compze-owner-rep, 2026-12-14).
      using var preparing = Calls.BeginPrepare();
      AssertNoPublishHasFailed();
      foreach(var session in _sessions.Values)
      {
         _sessionsThatBeganPreparing.Add(session);
         session.Prepare();
      }
      _hasPrepared = true;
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

   protected override void OnRollback()
   {
      foreach(var session in _sessionsThatBeganPreparing) session.Rollback();
   }
}
